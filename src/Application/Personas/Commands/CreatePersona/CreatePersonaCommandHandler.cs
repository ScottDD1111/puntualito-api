using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Common.Models;
using CleanArchitecture.Application.Personas.Dtos;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System.Security.Cryptography;
using System.Text;

namespace CleanArchitecture.Application.Personas.Commands.CreatePersona;

public class CreatePersonaCommandHandler : IRequestHandler<CreatePersonaCommand, CreatePersonaResult>
{
    private readonly IApplicationDbContext _context;
    private readonly IUser _currentUserService;
    private readonly IAppLogger _logger;
    private readonly IRolePermissionService _permissionService;
    private readonly IGroupModeService _groupModeService;
    private readonly IPhotoStorageService _photoStorageService;
    private readonly IFirmaDeFotos _firma;

    public CreatePersonaCommandHandler(
        IApplicationDbContext context,
        IUser currentUserService,
        IAppLogger logger,
        IRolePermissionService permissionService,
        IGroupModeService groupModeService,
        IPhotoStorageService photoStorageService,
        IFirmaDeFotos firma)
    {
        _context = context;
        _currentUserService = currentUserService;
        _logger = logger;
        _permissionService = permissionService;
        _groupModeService = groupModeService;
        _photoStorageService = photoStorageService;
        _firma = firma;
    }

    public async Task<CreatePersonaResult> Handle(CreatePersonaCommand request, CancellationToken cancellationToken)
    {
        try
        {
            _logger.LogInformation("Creating persona: {FirstName} {LastName}",
                typeof(CreatePersonaCommandHandler), request.FirstName, request.LastName);

            // 1. Get current user and tenant
            var currentUserId = _currentUserService.PersonaId;
            if (string.IsNullOrEmpty(currentUserId) || !Guid.TryParse(currentUserId, out var currentUserGuid))
            {
                return CreatePersonaResult.Failure("Usuario no autenticado");
            }

            var currentUser = await _context.Personas
                .Include(u => u.Tenant)
                .FirstOrDefaultAsync(u => u.PersonaId == currentUserGuid, cancellationToken);

            if (currentUser == null)
            {
                return CreatePersonaResult.Failure("Usuario actual no encontrado");
            }

            // Get tenant (allow SUPER_ADMIN to create without tenant)
            Guid? targetTenantId = currentUser.TenantId;
            var targetTenant = currentUser.Tenant;

            // 2. Validate permissions
            if (!await _permissionService.HasAnyRoleAsync(currentUserGuid, "SUPER_ADMIN", "ADMIN", "DIRECTOR", "LEADER"))
            {
                return CreatePersonaResult.Failure("No tiene permisos para crear personas");
            }

            // 3. Validate unique constraints
            if (!string.IsNullOrEmpty(request.Email) && targetTenantId.HasValue)
            {
                var existingEmail = await _context.Personas
                    .AnyAsync(p => p.TenantId == targetTenantId && p.Email == request.Email, cancellationToken);
                if (existingEmail)
                {
                    return CreatePersonaResult.Failure($"Ya existe una persona con el email '{request.Email}'");
                }
            }

            if (!string.IsNullOrEmpty(request.DocumentNumber) && targetTenantId.HasValue)
            {
                var existingDoc = await _context.Personas
                    .AnyAsync(p => p.TenantId == targetTenantId && p.DocumentNumber == request.DocumentNumber, cancellationToken);
                if (existingDoc)
                {
                    return CreatePersonaResult.Failure($"Ya existe una persona con el documento '{request.DocumentNumber}'");
                }
            }

            if (!string.IsNullOrEmpty(request.EmployeeNumber) && targetTenantId.HasValue)
            {
                var existingEmpNum = await _context.Personas
                    .AnyAsync(p => p.TenantId == targetTenantId && p.EmployeeNumber == request.EmployeeNumber, cancellationToken);
                if (existingEmpNum)
                {
                    return CreatePersonaResult.Failure($"Ya existe una persona con el número de empleado '{request.EmployeeNumber}'");
                }
            }

            // 4. Validate group if specified
            Group? targetGroup = null;
            GroupModeConfigDto? groupConfig = null;
            if (request.GroupId.HasValue)
            {
                targetGroup = await _context.Groups
                    .Include(g => g.Mode)
                    .FirstOrDefaultAsync(g => g.GroupId == request.GroupId.Value && g.TenantId == targetTenantId, cancellationToken);

                if (targetGroup == null)
                {
                    return CreatePersonaResult.Failure("El grupo especificado no existe o no pertenece a su organización");
                }

                groupConfig = await _groupModeService.GetGroupConfigAsync(request.GroupId.Value, cancellationToken);
            }

            // 5. Validate roles
            if (!request.RoleIds.Any())
            {
                return CreatePersonaResult.Failure("Debe especificar al menos un rol");
            }

            var validRoles = await _context.Roles
                .Where(r => request.RoleIds.Contains(r.RoleId))
                .ToListAsync(cancellationToken);

            if (validRoles.Count != request.RoleIds.Count)
            {
                return CreatePersonaResult.Failure("Uno o más roles especificados no son válidos");
            }

            // 6. Validate credentials if required
            if (request.HasCredentials)
            {
                if (string.IsNullOrEmpty(request.Email))
                {
                    return CreatePersonaResult.Failure("El email es requerido cuando la persona tiene credenciales");
                }
                if (string.IsNullOrEmpty(request.Password))
                {
                    return CreatePersonaResult.Failure("La contraseña es requerida cuando la persona tiene credenciales");
                }
            }

            // 7. Validate tenant limits
            if (targetTenantId.HasValue)
            {
                var personaCount = await _context.Personas
                    .CountAsync(p => p.TenantId == targetTenantId && p.IsActive, cancellationToken);

                var maxPersons = targetTenant?.MaxPersons ?? int.MaxValue;
                if (personaCount >= maxPersons)
                {
                    return CreatePersonaResult.Failure($"Se ha alcanzado el límite máximo de personas ({maxPersons})");
                }
            }

            // 8. Process photo if provided
            string? photoUrl = null;
            string? thumbnailUrl = null;
            string? photoFileHash = null;

            if (!string.IsNullOrEmpty(request.PhotoData) && targetTenantId.HasValue)
            {
                if (groupConfig?.CanUploadPhotoOnCreate == true)
                {
                    try
                    {
                        var photoResult = await _photoStorageService.SavePhotoAsync(
                            request.PhotoData,
                            Guid.NewGuid().ToString(),
                            targetTenantId.Value);

                        photoUrl = photoResult.PhotoUrl;
                        thumbnailUrl = photoResult.ThumbnailUrl;
                        // PhotoFileHash not available from PhotoUploadResult
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning("Failed to process photo, continuing without photo: {Error}",
                            typeof(CreatePersonaCommandHandler), ex.Message);
                    }
                }
            }

            // 9. Hash password if credentials are set
            string? passwordHash = null;
            string? passwordSalt = null;
            if (request.HasCredentials && !string.IsNullOrEmpty(request.Password))
            {
                var (hash, salt) = HashPassword(request.Password);
                passwordHash = hash;
                passwordSalt = salt;
            }

            // 10. Determine enrollment status
            var enrollmentStatus = EnrollmentStatus.Pending;
            var enrollmentMethod = string.Empty;

            if (!string.IsNullOrEmpty(photoUrl) && groupConfig?.GroupMode == "SUPERVISOR_ASSISTED")
            {
                enrollmentStatus = EnrollmentStatus.Enrolled;
                enrollmentMethod = "SUPERVISOR";
            }

            // 11. Create the persona
            var personaId = Guid.NewGuid();
            var newPersona = new Persona
            {
                PersonaId = personaId,
                TenantId = targetTenantId,
                GroupId = request.GroupId,

                // External IDs
                ExternalId = request.ExternalId,
                EmployeeNumber = request.EmployeeNumber,

                // Personal data
                FirstName = request.FirstName.Trim(),
                LastName = request.LastName.Trim(),
                DocumentNumber = request.DocumentNumber?.Trim(),
                Position = request.Position.Trim(),
                PhoneNumber = request.PhoneNumber,

                // Organizational
                ManagerId = request.ManagerId,
                Department = request.Department,
                CostCenter = request.CostCenter,

                // Employment
                EmploymentType = request.EmploymentType,
                StartDate = request.StartDate,

                // Localization
                Locale = request.Locale,
                Timezone = request.Timezone,

                // Credentials
                HasCredentials = request.HasCredentials,
                Username = request.Username,
                Email = request.Email,
                PasswordHash = passwordHash,
                PasswordSalt = passwordSalt,

                // Access control
                CanMarkOwnAttendance = request.CanMarkOwnAttendance,
                HasMobileAccess = request.HasMobileAccess,

                // Enrollment
                EnrollmentStatus = enrollmentStatus,
                EnrollmentMethod = enrollmentMethod,
                ProfilePhotoUrl = photoUrl,
                ThumbnailUrl = thumbnailUrl,
                PhotoFileHash = photoFileHash,

                // Status
                IsActive = true,

                // Extensibility
                Metadata = request.Metadata
            };

            _context.Personas.Add(newPersona);

            // 12. Create role assignments
            foreach (var roleId in request.RoleIds)
            {
                var personaRole = new PersonaRole
                {
                    PersonaRoleId = Guid.NewGuid(),
                    PersonaId = personaId,
                    RoleId = roleId,
                    IsActive = true,
                    Priority = validRoles.FindIndex(r => r.RoleId == roleId) * 10 + 100,
                    AssignedAt = DateTimeOffset.UtcNow,
                    AssignedBy = currentUserId
                };
                _context.PersonaRoles.Add(personaRole);
            }

            await _context.SaveChangesAsync(cancellationToken);

            _logger.LogInformation("Persona created successfully: {PersonaId}", typeof(CreatePersonaCommandHandler), personaId);

            // 13. Build response
            var primaryRole = validRoles.FirstOrDefault();
            var personaDto = new PersonaDto
            {
                PersonaId = personaId,
                TenantId = targetTenantId,
                GroupId = request.GroupId,
                GroupName = targetGroup?.Name,
                FirstName = newPersona.FirstName,
                LastName = newPersona.LastName,
                FullName = $"{newPersona.FirstName} {newPersona.LastName}",
                DocumentNumber = newPersona.DocumentNumber,
                EmployeeNumber = newPersona.EmployeeNumber,
                Position = newPersona.Position,
                PhoneNumber = newPersona.PhoneNumber,
                Email = newPersona.Email,
                Department = newPersona.Department,
                HasCredentials = newPersona.HasCredentials,
                Username = newPersona.Username,
                CanMarkOwnAttendance = newPersona.CanMarkOwnAttendance,
                HasMobileAccess = newPersona.HasMobileAccess,
                PrimaryRoleKey = primaryRole?.RoleKey ?? string.Empty,
                PrimaryRoleName = primaryRole?.Name ?? string.Empty,
                ActiveRoles = validRoles.Select(r => r.RoleKey).ToList(),
                EnrollmentStatus = newPersona.EnrollmentStatus,
                ProfilePhotoUrl = _firma.Firmar(newPersona.ProfilePhotoUrl),
                ThumbnailUrl = _firma.Firmar(newPersona.ThumbnailUrl),
                EnrolledAt = newPersona.EnrolledAt,
                EnrollmentMethod = newPersona.EnrollmentMethod,
                IsActive = newPersona.IsActive,
                Created = newPersona.Created,
                GroupModeKey = groupConfig?.GroupMode,
                GroupModeName = groupConfig?.GroupModeName
            };

            return CreatePersonaResult.Success(personaId, personaDto);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating persona: {FirstName} {LastName}",
                typeof(CreatePersonaCommandHandler), request.FirstName, request.LastName);
            return CreatePersonaResult.Failure("Error interno del sistema al crear la persona");
        }
    }

    private static (string hash, string salt) HashPassword(string password)
    {
        // Generate a random salt
        var saltBytes = new byte[32];
        using (var rng = RandomNumberGenerator.Create())
        {
            rng.GetBytes(saltBytes);
        }
        var salt = Convert.ToBase64String(saltBytes);

        // Hash password using SHA256 (matches LoginPersonaCommandHandler.VerifyPassword)
        using var sha256 = SHA256.Create();
        var saltedPassword = password + salt;
        var bytes = Encoding.UTF8.GetBytes(saltedPassword);
        var hash = Convert.ToBase64String(sha256.ComputeHash(bytes));

        return (hash, salt);
    }
}
