using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Common.Models;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System.Security.Cryptography;
using System.Text;
using CleanArchitecture.Application.Common.Planillas;

namespace CleanArchitecture.Application.Features.Groups.Commands.BulkCreatePersons;

public class BulkCreatePersonsCommandHandler : IRequestHandler<BulkCreatePersonsCommand, BulkCreatePersonsResult>
{
    private readonly IApplicationDbContext _context;
    private readonly IUser _currentUserService;
    private readonly IAppLogger _logger;
    private readonly IRolePermissionService _permissionService;
    private readonly IGroupModeService _groupModeService;

    public BulkCreatePersonsCommandHandler(
        IApplicationDbContext context,
        IUser currentUserService,
        IAppLogger logger,
        IRolePermissionService permissionService,
        IGroupModeService groupModeService)
    {
        _context = context;
        _currentUserService = currentUserService;
        _logger = logger;
        _permissionService = permissionService;
        _groupModeService = groupModeService;
    }

    public async Task<BulkCreatePersonsResult> Handle(BulkCreatePersonsCommand request, CancellationToken cancellationToken)
    {
        try
        {
            // 1. Obtener usuario actual y su grupo (si es Director)
            var currentUserId = _currentUserService.PersonaId;
            if (string.IsNullOrEmpty(currentUserId) || !Guid.TryParse(currentUserId, out var currentUserGuid))
            {
                return BulkCreatePersonsResult.Failure("Usuario no autenticado");
            }

            // 2. Buscar el grupo que dirige este Director
            var directorGroup = await _context.Groups
                .FirstOrDefaultAsync(g => g.DirectorPersonaId == currentUserGuid && g.IsActive && !g.Archived, cancellationToken);

            if (directorGroup == null)
            {
                return BulkCreatePersonsResult.Failure("Director no tiene un grupo asignado para importación masiva");
            }

            var groupId = directorGroup.GroupId;

            _logger.LogInformation("Processing bulk create persons for group {GroupId} from database",
                typeof(BulkCreatePersonsCommandHandler), groupId);

            // 3. Validar usuario actual y permisos
            var validationResult = await ValidateUserAndPermissions(groupId, cancellationToken);
            if (!validationResult.IsValid)
            {
                return BulkCreatePersonsResult.Failure(validationResult.ErrorMessage);
            }

            var currentPersona = validationResult.CurrentPersona!;
            var group = validationResult.Group!;

            // 4. Procesar archivo Excel
            var excelProcessingResult = ProcessExcelFile(request.ExcelFile);
            if (!excelProcessingResult.IsSuccess)
            {
                return BulkCreatePersonsResult.Failure(excelProcessingResult.ErrorMessage!);
            }

            var personsFromExcel = excelProcessingResult.Persons!;
            _logger.LogInformation("Parsed {Count} persons from Excel file",
                typeof(BulkCreatePersonsCommandHandler), personsFromExcel.Count);

            // 5. Obtener modo del grupo para determinar EnrollmentStatus
            var groupConfig = await _groupModeService.GetGroupConfigAsync(group.GroupId, cancellationToken);

            // 6. Crear todas las personas
            var results = new List<PersonCreationResult>();
            var successCount = 0;

            foreach (var item in personsFromExcel.Select((p, i) => new { personData = p, rowNumber = i + 2 }))
            {
                var personResult = await CreateOrUpdatePersona(
                    item.personData,
                    group,
                    currentPersona.TenantId!.Value,
                    item.rowNumber,
                    request.OverwriteExisting,
                    groupConfig.GroupMode,
                    cancellationToken);

                results.Add(personResult);
                if (personResult.IsSuccess)
                {
                    successCount++;
                }
            }

            // 7. Guardar cambios
            await _context.SaveChangesAsync(cancellationToken);

            _logger.LogInformation("Bulk create completed: {Success}/{Total} persons created successfully",
                typeof(BulkCreatePersonsCommandHandler), successCount, results.Count);

            return BulkCreatePersonsResult.Success(results, successCount);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error processing bulk create persons for group from database",
                typeof(BulkCreatePersonsCommandHandler));
            return BulkCreatePersonsResult.Failure("Error interno del sistema al procesar el archivo");
        }
    }

    private async Task<(bool IsValid, string ErrorMessage, Persona? CurrentPersona, Group? Group)> ValidateUserAndPermissions(
        Guid groupId, CancellationToken cancellationToken)
    {
        // Validar usuario actual
        var currentUserId = _currentUserService.PersonaId;
        if (string.IsNullOrEmpty(currentUserId) || !Guid.TryParse(currentUserId, out var currentUserGuid))
        {
            return (false, "Usuario no autenticado", null, null);
        }

        var currentPersona = await _context.Personas
            .FirstOrDefaultAsync(p => p.PersonaId == currentUserGuid, cancellationToken);

        if (currentPersona?.TenantId == null)
        {
            return (false, "Usuario sin tenant válido", null, null);
        }

        // Validar que el grupo existe y pertenece al tenant
        var group = await _context.Groups
            .Include(g => g.Tenant)
            .FirstOrDefaultAsync(g => g.GroupId == groupId &&
                                     g.TenantId == currentPersona.TenantId, cancellationToken);

        if (group == null)
        {
            return (false, "Grupo no encontrado o no pertenece a su organización", null, null);
        }

        // Validar permisos para crear personas en masa
        var hasPermission = await ValidateCreationPermissions(currentUserGuid, group);
        if (!hasPermission.IsValid)
        {
            return (false, hasPermission.ErrorMessage, null, null);
        }

        return (true, string.Empty, currentPersona, group);
    }

    private async Task<(bool IsValid, string ErrorMessage)> ValidateCreationPermissions(Guid currentUserId, Group group)
    {
        var isAdmin = await _permissionService.HasAnyRoleAsync(currentUserId, "ADMIN");
        var isDirector = await _permissionService.HasAnyRoleAsync(currentUserId, "DIRECTOR");

        return EvaluateCreationPermission(isAdmin, isDirector, currentUserId, group.DirectorPersonaId);
    }

    /// <summary>
    /// Decide si una persona puede importar en masa sobre un grupo.
    ///
    /// Es public static a proposito: la regla es una decision pura, y asi queda cubierta
    /// por tests sin montar un IApplicationDbContext mockeado (el query de Groups usa
    /// .Include(g => g.Tenant), que no funciona con DbSets mockeados).
    ///
    /// El aislamiento por tenant ya esta garantizado antes de llegar aca:
    /// ValidateUserAndPermissions solo resuelve grupos cuyo TenantId coincide con el de la
    /// persona autenticada. Por eso un ADMIN no necesita un chequeo de grupo adicional.
    ///
    /// SUPER_ADMIN queda fuera deliberadamente: su TenantId es null y
    /// ValidateUserAndPermissions corta antes con "Usuario sin tenant valido", asi que
    /// incluirlo aca seria codigo muerto. Para que pudiera importar habria que aceptar un
    /// tenantId en BulkCreatePersonsCommand, que hoy no existe.
    /// </summary>
    public static (bool IsValid, string ErrorMessage) EvaluateCreationPermission(
        bool isAdmin,
        bool isDirector,
        Guid currentUserId,
        Guid? groupDirectorPersonaId)
    {
        // ADMIN del tenant: puede importar en cualquier grupo de su organizacion.
        // Se evalua primero para que alguien que tenga ADMIN y DIRECTOR a la vez no
        // quede restringido al grupo que dirige.
        if (isAdmin)
        {
            return (true, string.Empty);
        }

        // DIRECTOR: solo sobre el grupo que dirige.
        if (isDirector)
        {
            if (groupDirectorPersonaId == currentUserId)
            {
                return (true, string.Empty);
            }
            return (false, "Solo puede importar personas en el grupo que usted dirige");
        }

        return (false, "Solo un Administrador o el Director del grupo pueden realizar importación masiva de personas");
    }

    /// <summary>
    /// Delega en PlanillaDePersonas, que ubica las columnas por ENCABEZADO.
    ///
    /// Antes se leia por posicion (celda 1, 2, 3...). Si el cliente reordenaba o insertaba
    /// una columna, se leia el dato de al lado y no fallaba nada: quedaba todo corrido en
    /// silencio. Con una planilla que llena el cliente, eso no es un caso raro.
    /// </summary>
    private (bool IsSuccess, string? ErrorMessage, List<PersonExcelData>? Persons, IReadOnlyList<ProblemaDeFila> Problemas) ProcessExcelFile(
        FileUpload excelFile)
    {
        using var stream = excelFile.Stream;
        var lectura = PlanillaDePersonas.Leer(stream);

        if (!lectura.EsValida)
        {
            return (false, lectura.Error, null, Array.Empty<ProblemaDeFila>());
        }

        var personas = lectura.Filas.Select(f => new PersonExcelData
        {
            NumeroDeFila = f.NumeroDeFila,
            DocumentNumber = f.Documento,
            FirstName = f.Nombre,
            LastName = f.Apellido,
            Position = f.Puesto ?? string.Empty,
            Email = f.Email,
            Grupo = f.Grupo,
            TarifaPorHora = f.TarifaPorHora,
        }).ToList();

        return personas.Count == 0 && lectura.Problemas.Count == 0
            ? (false, "No se encontraron filas con datos.", null, lectura.Problemas)
            : (true, null, personas, lectura.Problemas);
    }

    private async Task<PersonCreationResult> CreateOrUpdatePersona(
        PersonExcelData personData,
        Group group,
        Guid tenantId,
        int rowNumber,
        bool overwriteExisting,
        string? groupMode,
        CancellationToken cancellationToken)
    {
        try
        {
            // Validar formato de datos
            var validationResult = ValidatePersonData(personData, rowNumber);
            if (!validationResult.IsValid)
            {
                return PersonCreationResult.Failure(rowNumber, personData.DocumentNumber,
                    $"{personData.FirstName} {personData.LastName}", validationResult.ErrorMessage);
            }

            // Verificar si ya existe persona con este DocumentNumber
            var existingPersona = await _context.Personas
                .FirstOrDefaultAsync(p => p.DocumentNumber == personData.DocumentNumber &&
                                         p.TenantId == tenantId, cancellationToken);

            if (existingPersona != null)
            {
                if (!overwriteExisting)
                {
                    return PersonCreationResult.Failure(rowNumber, personData.DocumentNumber,
                        $"{personData.FirstName} {personData.LastName}",
                        "Ya existe una persona con este DocumentNumber");
                }

                // Actualizar persona existente
                existingPersona.FirstName = personData.FirstName;
                existingPersona.LastName = personData.LastName;
                existingPersona.Position = personData.Position ?? string.Empty;
                existingPersona.GroupId = group.GroupId;
                existingPersona.IsActive = true;


                // Update credentials if provided
                if (!string.IsNullOrEmpty(personData.Email))
                {
                    existingPersona.Email = personData.Email;
                    existingPersona.HasCredentials = true;
                    existingPersona.CanMarkOwnAttendance = true;

                    // La planilla ya no trae contrasenas. Si hay email se deja una clave
                    // temporal; la credencial real la elige la persona al activarse.
                    {
                        var (hash, salt) = HashPassword(GenerateTemporaryPassword());
                        existingPersona.PasswordHash = hash;
                        existingPersona.PasswordSalt = salt;
                    }
                }

                return PersonCreationResult.Success(rowNumber, personData.DocumentNumber,
                    $"{personData.FirstName} {personData.LastName}", existingPersona.PersonaId);
            }

            // Determinar EnrollmentStatus según modo del grupo
            var enrollmentStatus = EnrollmentStatus.Pending;
            var enrollmentMethod = string.Empty;

            // SUPERVISOR_ASSISTED: personas están Enrolled desde creación (el supervisor ya las validó)
            if (groupMode == "SUPERVISOR_ASSISTED")
            {
                enrollmentStatus = EnrollmentStatus.Enrolled;
                enrollmentMethod = "SUPERVISOR";
            }

            // Determine if should have credentials
            var hasCredentials = !string.IsNullOrEmpty(personData.Email);
            var canMarkOwnAttendance = hasCredentials;

            // Create new persona
            var newPersona = new Persona
            {
                PersonaId = Guid.NewGuid(),
                TenantId = tenantId,
                GroupId = group.GroupId,
                DocumentNumber = personData.DocumentNumber,
                FirstName = personData.FirstName,
                LastName = personData.LastName,
                Position = personData.Position ?? string.Empty,
                IsActive = true,
                EnrollmentStatus = enrollmentStatus,
                EnrollmentMethod = enrollmentMethod,
                HasCredentials = hasCredentials,
                CanMarkOwnAttendance = canMarkOwnAttendance
            };

            // Set credentials if email provided
            if (!string.IsNullOrEmpty(personData.Email))
            {
                newPersona.Email = personData.Email;
                // Clave temporal: la credencial real la elige la persona al activarse.
                var password = GenerateTemporaryPassword();
                var (hash, salt) = HashPassword(password);
                newPersona.PasswordHash = hash;
                newPersona.PasswordSalt = salt;
            }

            _context.Personas.Add(newPersona);

            // La planilla no trae rol: todo el que se importa nace WORKER. Si hiciera
            // falta distinguir, se agrega la columna al contrato de la spec, no se adivina.
            var rolWorker = await _context.Roles.FirstOrDefaultAsync(r => r.RoleKey == "WORKER", cancellationToken);
            if (rolWorker != null)
            {
                _context.PersonaRoles.Add(PersonaRole.Create(
                    personaId: newPersona.PersonaId,
                    roleId: rolWorker.RoleId,
                    assignedBy: "IMPORTACION_MASIVA",
                    priority: 0));
            }

            return PersonCreationResult.Success(rowNumber, personData.DocumentNumber,
                $"{personData.FirstName} {personData.LastName}", newPersona.PersonaId);
        }
        catch (Exception ex)
        {
            return PersonCreationResult.Failure(rowNumber, personData.DocumentNumber,
                $"{personData.FirstName} {personData.LastName}",
                $"Error procesando persona: {ex.Message}");
        }
    }

    private (bool IsValid, string ErrorMessage) ValidatePersonData(PersonExcelData personData, int rowNumber)
    {
        // Validar DocumentNumber
        if (string.IsNullOrWhiteSpace(personData.DocumentNumber))
        {
            return (false, "DocumentNumber es requerido");
        }

        if (personData.DocumentNumber.Length > 50)
        {
            return (false, "DocumentNumber no puede exceder 50 caracteres");
        }

        // Validar nombres
        if (string.IsNullOrWhiteSpace(personData.FirstName))
        {
            return (false, "FirstName es requerido");
        }

        if (personData.FirstName.Length > 100)
        {
            return (false, "FirstName no puede exceder 100 caracteres");
        }

        if (string.IsNullOrWhiteSpace(personData.LastName))
        {
            return (false, "LastName es requerido");
        }

        if (personData.LastName.Length > 100)
        {
            return (false, "LastName no puede exceder 100 caracteres");
        }

        // Validar Position
        if (!string.IsNullOrEmpty(personData.Position) && personData.Position.Length > 100)
        {
            return (false, "Position no puede exceder 100 caracteres");
        }

        // Validar Email formato
        if (!string.IsNullOrEmpty(personData.Email))
        {
            if (personData.Email.Length > 256)
            {
                return (false, "Email no puede exceder 256 caracteres");
            }

            if (!IsValidEmail(personData.Email))
            {
                return (false, "Email tiene un formato inválido");
            }
        }


        return (true, string.Empty);
    }

    private bool IsValidEmail(string email)
    {
        try
        {
            var addr = new System.Net.Mail.MailAddress(email);
            return addr.Address == email;
        }
        catch
        {
            return false;
        }
    }

    private string GenerateTemporaryPassword()
    {
        const string chars = "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnpqrstuvwxyz23456789";
        var random = new Random();
        return new string(Enumerable.Repeat(chars, 8)
            .Select(s => s[random.Next(s.Length)]).ToArray()) + "!";
    }

    private static (string Hash, string Salt) HashPassword(string password)
    {
        var saltBytes = new byte[16];
        using (var rng = RandomNumberGenerator.Create())
        {
            rng.GetBytes(saltBytes);
        }
        var salt = Convert.ToBase64String(saltBytes);

        using var sha256 = SHA256.Create();
        var saltedPassword = Encoding.UTF8.GetBytes(password + salt);
        var hashBytes = sha256.ComputeHash(saltedPassword);
        var hash = Convert.ToBase64String(hashBytes);

        return (hash, salt);
    }
}
