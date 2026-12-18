using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Personas.Dtos;
using CleanArchitecture.Application.Tenants.Common;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System.Security.Cryptography;
using System.Text;

namespace CleanArchitecture.Application.Tenants.Commands.CreateTenant;

public class CreateTenantCommandHandler : IRequestHandler<CreateTenantCommand, CreateTenantResult>
{
    private const string SupervisorAssistedModeKey = "SUPERVISOR_ASSISTED";

    private readonly IApplicationDbContext _context;
    private readonly IAppLogger _logger;
    private readonly ICurrentUserService _currentUser;
    private readonly IRolePermissionService _permissions;

    public CreateTenantCommandHandler(
        IApplicationDbContext context,
        IAppLogger logger,
        ICurrentUserService currentUser,
        IRolePermissionService permissions)
    {
        _context = context;
        _logger = logger;
        _currentUser = currentUser;
        _permissions = permissions;
    }

    public async Task<CreateTenantResult> Handle(CreateTenantCommand request, CancellationToken cancellationToken)
    {
        try
        {
            _logger.LogInformation("Creating tenant with code {TenantCode}", typeof(CreateTenantCommandHandler), request.TenantCode);

            // 1. Validar que el TenantCode no existe
            var existingTenant = await _context.Tenants
                .FirstOrDefaultAsync(t => t.TenantCode == request.TenantCode, cancellationToken);

            if (existingTenant != null)
            {
                return CreateTenantResult.Failure($"Ya existe un tenant con el código '{request.TenantCode}'");
            }

            // 2. Validar que el email del admin no existe
            var existingUser = await _context.Personas
                .FirstOrDefaultAsync(u => u.Email == request.AdminEmail, cancellationToken);

            if (existingUser != null)
            {
                return CreateTenantResult.Failure($"Ya existe un usuario con el email '{request.AdminEmail}'");
            }

            // 3. Feature flags elegidos en el alta.
            //
            // GATE: POST /api/tenants es AllowAnonymous (es el alta publica). Sin este
            // chequeo, cualquiera sin autenticar se autoprovisionaria una empresa con
            // publicApi, biometricDevices y facialRecognition prendidos, salteandose por
            // completo el gate de SUPER_ADMIN que si tiene PUT /tenants/{id}/features.
            //
            // Se RECHAZA en vez de ignorar: un 201 que descarta en silencio las features
            // elegidas es el mismo modo de falla que el contrato existe para evitar.
            // Un alta sin "features" sigue siendo anonima y no cambia en nada.
            // Crear una empresa es una operacion de plataforma. El endpoint ya exige estar
            // autenticado; aca se exige ademas el rol, para que un ADMIN de una empresa no
            // pueda crear otras.
            if (!await EsSuperAdminAsync())
            {
                return CreateTenantResult.Failure("Solo un SUPER_ADMIN puede crear empresas.");
            }

            var features = request.Features ?? TenantFeaturesInput.Defaults();

            // El modo supervisor se toca por DOS lados: el flag y la lista de modos. NO son
            // lo mismo, y la relacion es en UNA sola direccion.
            //
            // El flag dice "esta empresa tiene contratada la feature". La lista dice "estos
            // modos estan habilitados". Tener la feature sin habilitar el modo es un estado
            // legitimo —contratada pero todavia sin usar— y es inofensivo: GroupModeService
            // lee TenantModes, asi que el modo simplemente no se ofrece.
            //
            // La combinacion al reves SI rompe: el modo habilitado sin el flag deja crear
            // grupos en modo supervisor donde despues nadie puede fichar
            // (MarkAttendanceSupervisorCommandHandler rechaza la marca). Por eso esa, y
            // solo esa, se reconcilia. Contrato seccion 11.
            var enabledModes = new List<string>(request.EnabledModes);
            var modoSupervisorPedido = enabledModes.Contains(SupervisorAssistedModeKey, StringComparer.OrdinalIgnoreCase);
            var supervisorMode = features.SupervisorMode || modoSupervisorPedido;

            // 4. Crear el tenant
            var tenant = new Tenant
            {
                TenantId = Guid.NewGuid(),
                TenantCode = request.TenantCode.ToUpperInvariant(),
                Name = request.Name,
                Industry = request.Industry,
                Timezone = request.Timezone,
                IsActive = request.IsActive,
                MaxUsers = request.MaxUsers,
                MaxPersons = request.MaxPersons,

                // Feature flags explicitos. Contrato: docs/07-contrato-feature-flags.md
                // Se escriben aca aunque coincidan con los defaults del entity, para que
                // el alta de un tenant no dependa de un default que alguien puede cambiar
                // sin darse cuenta de que afecta a los clientes nuevos.
                LaborCostsEnabled = features.LaborCosts,
                FacialRecognitionEnabled = features.FacialRecognition,
                SupervisorModeEnabled = supervisorMode,
                BiometricDevicesEnabled = features.BiometricDevices,
                OvertimeApprovalWorkflowEnabled = features.OvertimeApprovalWorkflow,
                DirectorRoleEnabled = features.DirectorRole,
                PublicApiEnabled = features.PublicApi,

                // Punto de partida de v1. TenantOvertimePolicy.Apply lo alinea enseguida
                // con el flag; se dejan escritos igual para no depender del default del
                // entity.
                OvertimeRequiresApproval = false,
                OvertimePaymentMode = OvertimePaymentMode.Automatic
            };

            // La politica de horas extra va en el MISMO acto de escritura que el flag y
            // coherente con el. Es el mismo arbol que usa el update de features: si cada
            // camino tuviera su copia, el mismo set de flags daria politicas distintas
            // segun si se eligio al crear o despues, y la que quedaria mal es la que toca
            // plata. Contrato seccion 5.
            var efectosOvertime = new List<string>();
            TenantOvertimePolicy.Apply(tenant, features.OvertimeApprovalWorkflow, efectosOvertime);

            _context.Tenants.Add(tenant);

            // 4. Crear configuraciones del tenant
            CreateTenantSettings(tenant.TenantId, request, cancellationToken);

            // 5. Obtener el rol ADMIN
            var adminRole = await _context.Roles
                .FirstOrDefaultAsync(r => r.RoleKey == "ADMIN", cancellationToken);

            if (adminRole == null)
            {
                return CreateTenantResult.Failure("No se encontró el rol ADMIN en el sistema");
            }

            // 6. Generar hash de contraseña
            var passwordSalt = GeneratePasswordSalt();
            var passwordHash = HashPassword(request.AdminPassword, passwordSalt);

            // 7. Crear el usuario administrador (Persona con credenciales)
            var adminPersona = new Persona
            {
                PersonaId = Guid.NewGuid(),
                TenantId = tenant.TenantId,
                Email = request.AdminEmail.ToLowerInvariant(),
                PasswordHash = passwordHash,
                PasswordSalt = passwordSalt,
                FirstName = request.AdminFirstName,
                LastName = request.AdminLastName,
                IsActive = true,
                HasMobileAccess = true,
                HasCredentials = true,
                CanMarkOwnAttendance = false,  // Admin doesn't mark attendance
                GroupId = null  // Admin has no group
            };

            _context.Personas.Add(adminPersona);

            // 8. Crear PersonaRole para asignar el rol ADMIN
            var personaRole = PersonaRole.Create(
                personaId: adminPersona.PersonaId,
                roleId: adminRole.RoleId,
                assignedBy: "SYSTEM_TENANT_CREATION",
                priority: 0);

            _context.PersonaRoles.Add(personaRole);

            // 9. Configurar modos habilitados para el tenant
            var availableModes = await SetupTenantModesAsync(tenant.TenantId, enabledModes, request.ModeSettings, cancellationToken);

            // 9b. Turnos base de la empresa. Spec: docs/02-modulos.md, modulo 1.
            SembrarTurnosBase(tenant.TenantId);

            // 10. Guardar todos los cambios
            await _context.SaveChangesAsync(cancellationToken);

            _logger.LogInformation("Tenant created successfully: {TenantId} - {TenantCode} with admin user {UserId}",
                typeof(CreateTenantCommandHandler), tenant.TenantId, tenant.TenantCode, adminPersona.PersonaId);

            // 11. Preparar respuesta
            var tenantSetup = new TenantSetupDto
            {
                TenantId = tenant.TenantId,
                TenantCode = tenant.TenantCode,
                Name = tenant.Name,
                Industry = tenant.Industry,
                Timezone = tenant.Timezone,
                MaxUsers = tenant.MaxUsers,
                MaxPersons = tenant.MaxPersons,
                IsActive = tenant.IsActive,
                EnabledModes = enabledModes,

                // Confirma los 7 flags COMO QUEDARON ESCRITOS. Sin esto no hay forma de
                // notar que un flag elegido no se aplico, ni de ver la reconciliacion de
                // supervisorMode. From() es el unico traductor columna -> clave.
                Features = TenantFeaturesDto.From(tenant),
                CreatedAt = DateTime.UtcNow,
                AdminUser = new AdminUserDto
                {
                    UserId = adminPersona.PersonaId,
                    Email = adminPersona.Email,
                    FirstName = adminPersona.FirstName,
                    LastName = adminPersona.LastName,
                    Role = "ADMIN",
                    CreatedAt = DateTime.UtcNow
                },
                AppliedSettings = new TenantSettingsSummaryDto
                {
                    BiometricSettings = new BiometricSettingsSummaryDto
                    {
                        FacialRecognitionThreshold = request.BiometricSettings?.FacialRecognitionThreshold ?? 0.75m,
                        DeviceBiometricThreshold = request.BiometricSettings?.DeviceBiometricThreshold ?? 0.80m,
                        PinFallbackEnabled = request.BiometricSettings?.PinFallbackEnabled ?? true,
                        RequirePhotoEvidence = request.BiometricSettings?.RequirePhotoEvidence ?? false,
                        AllowCustomThresholdsByPerson = request.BiometricSettings?.AllowCustomThresholdsByPerson ?? false,
                        BiometricRetryLimit = request.BiometricSettings?.BiometricRetryLimit ?? 3
                    },
                    GeolocationSettings = new GeolocationSettingsSummaryDto
                    {
                        DefaultRadiusMeters = request.GeolocationSettings?.DefaultRadiusMeters ?? 500,
                        ValidationMode = request.GeolocationSettings?.ValidationMode ?? GeoValidationMode.Permissive,
                        AllowCustomRadiusByGroup = request.GeolocationSettings?.AllowCustomRadiusByGroup ?? true
                    },
                    ModeSettings = availableModes.Select(mode => new ModeSettingsSummaryDto
                    {
                        ModeKey = mode.ModeKey,
                        ModeName = mode.Name,
                        IsEnabled = true,
                        MaxGroupSize = request.ModeSettings?.GetValueOrDefault(mode.ModeKey)?.MaxGroupSize,
                        AutoConfirmThreshold = request.ModeSettings?.GetValueOrDefault(mode.ModeKey)?.AutoConfirmThreshold,
                        OfflineCapabilityEnabled = request.ModeSettings?.GetValueOrDefault(mode.ModeKey)?.OfflineCapabilityEnabled ?? true,
                        SyncFrequencyMinutes = request.ModeSettings?.GetValueOrDefault(mode.ModeKey)?.SyncFrequencyMinutes ?? 15,
                        EvidenceRetentionDays = request.ModeSettings?.GetValueOrDefault(mode.ModeKey)?.EvidenceRetentionDays ?? 30
                    }).ToList()
                }
            };
            return CreateTenantResult.Success(tenant.TenantId, tenant.TenantCode, adminPersona.PersonaId, tenantSetup);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating tenant with code {TenantCode}",
                typeof(CreateTenantCommandHandler), request.TenantCode);
            return CreateTenantResult.Failure("Error interno del sistema al crear el tenant");
        }
    }

    /// <summary>
    /// No tira excepcion: el alta es un endpoint anonimo y "no sos SUPER_ADMIN" es una
    /// respuesta esperable, no un error del sistema. El caller decide que hacer.
    /// </summary>
    private async Task<bool> EsSuperAdminAsync()
    {
        var personaId = _currentUser.PersonaId;

        if (string.IsNullOrEmpty(personaId) || !Guid.TryParse(personaId, out var personaGuid))
        {
            return false;
        }

        return await _permissions.HasRoleAsync(personaGuid, "SUPER_ADMIN");
    }

    /// <summary>
    /// Los tres turnos con los que arranca toda empresa: MANANA, TARDE y NOCHE.
    ///
    /// POR QUE SE SIEMBRAN. La planilla pide un turno por fila y exige que exista como
    /// ShiftTemplate.Code. Una empresa recien creada no tenia ninguno, asi que la primera
    /// importacion —la unica pantalla de configuracion que ve el cliente— habria fallado
    /// en todas las filas. Sin turno, ademas, el summary nace con IsScheduledToWork=false
    /// y el modulo de Reportes muestra CERO aunque la gente haya fichado: medido con una
    /// empresa real, 06:00 a 14:00 fichadas y el consolidado en 0 registros.
    ///
    /// Horarios y tolerancias: docs/02-modulos.md, modulo 1, paso 3 de la siembra.
    /// El que necesite otro turno lo crea en /admin/turnos; estos son el piso, no el techo.
    /// </summary>
    private void SembrarTurnosBase(Guid tenantId)
    {
        var turnos = new[]
        {
            (Code: "MANANA", Name: "Mañana", Desde: new TimeOnly(8, 0),  Hasta: new TimeOnly(17, 0)),
            (Code: "TARDE",  Name: "Tarde",  Desde: new TimeOnly(14, 0), Hasta: new TimeOnly(22, 0)),
            (Code: "NOCHE",  Name: "Noche",  Desde: new TimeOnly(22, 0), Hasta: new TimeOnly(6, 0)),
        };

        foreach (var turno in turnos)
        {
            _context.ShiftTemplates.Add(new ShiftTemplate
            {
                ShiftTemplateId = Guid.NewGuid(),
                TenantId = tenantId,
                Code = turno.Code,
                Name = turno.Name,
                StartTime = turno.Desde,
                EndTime = turno.Hasta,
                EntryToleranceMinutes = 10,
                ExitToleranceMinutes = 10,
                BreakMinutes = 0,
                IsActive = true,
            });
        }
    }

    private void CreateTenantSettings(Guid tenantId, CreateTenantCommand request, CancellationToken cancellationToken)
    {
        // Crear configuraciones biométricas
        var biometricSettings = new TenantBiometricSettings
        {
            TenantId = tenantId,
            FacialRecognitionThreshold = request.BiometricSettings?.FacialRecognitionThreshold ?? 0.75m,
            DeviceBiometricThreshold = request.BiometricSettings?.DeviceBiometricThreshold ?? 0.80m,
            PinFallbackEnabled = request.BiometricSettings?.PinFallbackEnabled ?? true,
            RequirePhotoEvidence = request.BiometricSettings?.RequirePhotoEvidence ?? false,
            AllowCustomThresholdsByPerson = request.BiometricSettings?.AllowCustomThresholdsByPerson ?? false,
            MinAllowedThreshold = request.BiometricSettings?.MinAllowedThreshold ?? 0.50m,
            MaxAllowedThreshold = request.BiometricSettings?.MaxAllowedThreshold ?? 0.95m,
            BiometricRetryLimit = request.BiometricSettings?.BiometricRetryLimit ?? 3
        };

        _context.TenantBiometricSettings.Add(biometricSettings);

        // Crear configuraciones de geolocalización (simplificado)
        var geolocationSettings = new TenantGeolocationSettings
        {
            TenantId = tenantId,
            DefaultRadiusMeters = request.GeolocationSettings?.DefaultRadiusMeters ?? 500,
            ValidationMode = request.GeolocationSettings?.ValidationMode ?? GeoValidationMode.Permissive,
            AllowCustomRadiusByGroup = request.GeolocationSettings?.AllowCustomRadiusByGroup ?? true
        };

        _context.TenantGeolocationSettings.Add(geolocationSettings);

        _logger.LogInformation("Created tenant settings for {TenantId}", typeof(CreateTenantCommandHandler), tenantId);
    }

    private async Task<List<Mode>> SetupTenantModesAsync(Guid tenantId, List<string> enabledModes, Dictionary<string, TenantModeSettingsDto>? modeSettings, CancellationToken cancellationToken)
    {
        // Obtener los modos del catálogo
        var availableModes = await _context.Modes
            .Where(m => enabledModes.Contains(m.ModeKey) && m.IsActive)
            .ToListAsync(cancellationToken);

        foreach (var mode in availableModes)
        {
            // Crear TenantMode
            var tenantMode = new TenantMode
            {
                TenantId = tenantId,
                ModeId = mode.ModeId,
                IsEnabled = true,
                Priority = 1
            };
            _context.TenantModes.Add(tenantMode);

            // Crear TenantModeSettings (con defaults o valores personalizados)
            var modeSettingsDto = modeSettings?.GetValueOrDefault(mode.ModeKey);

            var tenantModeSettings = new TenantModeSettings
            {
                TenantId = tenantId,
                ModeId = mode.ModeId,
                MaxGroupSize = modeSettingsDto?.MaxGroupSize,
                AutoConfirmThreshold = modeSettingsDto?.AutoConfirmThreshold,
                OfflineCapabilityEnabled = modeSettingsDto?.OfflineCapabilityEnabled ?? true,
                SyncFrequencyMinutes = modeSettingsDto?.SyncFrequencyMinutes ?? 15,
                EvidenceRetentionDays = modeSettingsDto?.EvidenceRetentionDays ?? 30,
                CustomConfiguration = modeSettingsDto?.CustomConfiguration
            };

            _context.TenantModeSettings.Add(tenantModeSettings);
        }

        _logger.LogInformation("Setup {ModeCount} modes for tenant {TenantId}",
            typeof(CreateTenantCommandHandler), availableModes.Count, tenantId);

        return availableModes;

    }

    private static string GeneratePasswordSalt()
    {
        var bytes = new byte[32];
        using var rng = RandomNumberGenerator.Create();
        rng.GetBytes(bytes);
        return Convert.ToBase64String(bytes);
    }

    private static string HashPassword(string password, string salt)
    {
        using var sha256 = SHA256.Create();
        var saltedPassword = password + salt;
        var bytes = Encoding.UTF8.GetBytes(saltedPassword);
        var hash = sha256.ComputeHash(bytes);
        return Convert.ToBase64String(hash);
    }
}
