using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Personas.Dtos;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System.Security.Cryptography;
using System.Text;

namespace CleanArchitecture.Application.Personas.Commands.UpdatePersona;

public class UpdatePersonaCommandHandler : IRequestHandler<UpdatePersonaCommand, UpdatePersonaResult>
{
    private readonly IApplicationDbContext _context;
    private readonly IUser _currentUserService;
    private readonly IAppLogger _logger;
    private readonly IRolePermissionService _permissionService;
    private readonly IFirmaDeFotos _firma;

    public UpdatePersonaCommandHandler(
        IApplicationDbContext context,
        IUser currentUserService,
        IAppLogger logger,
        IRolePermissionService permissionService,
        IFirmaDeFotos firma)
    {
        _context = context;
        _currentUserService = currentUserService;
        _logger = logger;
        _permissionService = permissionService;
        _firma = firma;
    }

    public async Task<UpdatePersonaResult> Handle(UpdatePersonaCommand request, CancellationToken cancellationToken)
    {
        try
        {
            // 1. Get current user
            var currentUserId = _currentUserService.PersonaId;
            if (string.IsNullOrEmpty(currentUserId) || !Guid.TryParse(currentUserId, out var currentUserGuid))
            {
                return UpdatePersonaResult.Failure("Usuario no autenticado");
            }

            // 2. Get persona to update
            var persona = await _context.Personas
                .Include(p => p.Group)
                .Include(p => p.PersonaRoles)
                    .ThenInclude(pr => pr.Role)
                .FirstOrDefaultAsync(p => p.PersonaId == request.PersonaId, cancellationToken);

            if (persona == null)
            {
                return UpdatePersonaResult.Failure("Persona no encontrada");
            }

            // 3. Validate permissions
            if (!await _permissionService.HasAnyRoleAsync(currentUserGuid, "SUPER_ADMIN", "ADMIN", "DIRECTOR", "LEADER"))
            {
                return UpdatePersonaResult.Failure("No tiene permisos para actualizar personas");
            }

            // 4. Update fields if provided
            if (!string.IsNullOrEmpty(request.FirstName))
                persona.FirstName = request.FirstName.Trim();

            if (!string.IsNullOrEmpty(request.LastName))
                persona.LastName = request.LastName.Trim();

            if (request.DocumentNumber != null)
                persona.DocumentNumber = request.DocumentNumber.Trim();

            if (request.EmployeeNumber != null)
                persona.EmployeeNumber = request.EmployeeNumber.Trim();

            if (request.ExternalId != null)
                persona.ExternalId = request.ExternalId;

            if (request.Position != null)
                persona.Position = request.Position.Trim();

            if (request.PhoneNumber != null)
                persona.PhoneNumber = request.PhoneNumber;

            if (request.GroupId.HasValue)
                persona.GroupId = request.GroupId.Value;

            if (request.ManagerId.HasValue)
                persona.ManagerId = request.ManagerId.Value;

            if (request.Department != null)
                persona.Department = request.Department;

            if (request.CostCenter != null)
                persona.CostCenter = request.CostCenter;

            if (request.EmploymentType != null)
                persona.EmploymentType = request.EmploymentType;

            if (request.StartDate.HasValue)
                persona.StartDate = request.StartDate.Value;

            if (request.TerminationDate.HasValue)
                persona.TerminationDate = request.TerminationDate.Value;

            if (request.Locale != null)
                persona.Locale = request.Locale;

            if (request.Timezone != null)
                persona.Timezone = request.Timezone;

            if (request.HasCredentials.HasValue)
                persona.HasCredentials = request.HasCredentials.Value;

            if (request.Email != null)
                persona.Email = request.Email;

            if (request.Username != null)
                persona.Username = request.Username;

            // Update password if provided
            if (!string.IsNullOrEmpty(request.NewPassword))
            {
                var (hash, salt) = HashPassword(request.NewPassword);
                persona.PasswordHash = hash;
                persona.PasswordSalt = salt;
            }

            if (request.CanMarkOwnAttendance.HasValue)
                persona.CanMarkOwnAttendance = request.CanMarkOwnAttendance.Value;

            if (request.HasMobileAccess.HasValue)
                persona.HasMobileAccess = request.HasMobileAccess.Value;

            if (request.IsActive.HasValue)
                persona.IsActive = request.IsActive.Value;

            if (request.Metadata != null)
                persona.Metadata = request.Metadata;

            // Update roles if provided
            if (request.RoleIds != null && request.RoleIds.Count > 0)
            {
                // Deactivate current roles
                foreach (var existingRole in persona.PersonaRoles.Where(pr => pr.IsActive))
                {
                    existingRole.IsActive = false;
                }

                // Add new roles
                var roles = await _context.Roles
                    .Where(r => request.RoleIds.Contains(r.RoleId))
                    .ToListAsync(cancellationToken);

                int priority = 1;
                foreach (var role in roles)
                {
                    var existingPersonaRole = persona.PersonaRoles
                        .FirstOrDefault(pr => pr.RoleId == role.RoleId);

                    if (existingPersonaRole != null)
                    {
                        // Reactivate existing role
                        existingPersonaRole.IsActive = true;
                        existingPersonaRole.Priority = priority++;
                    }
                    else
                    {
                        // Add new PersonaRole
                        var newPersonaRole = new Domain.Entities.PersonaRole
                        {
                            PersonaId = persona.PersonaId,
                            RoleId = role.RoleId,
                            AssignedAt = DateTimeOffset.UtcNow,
                            AssignedBy = currentUserGuid.ToString(),
                            IsActive = true,
                            Priority = priority++
                        };
                        _context.PersonaRoles.Add(newPersonaRole);
                    }
                }
            }

            await _context.SaveChangesAsync(cancellationToken);

            _logger.LogInformation("Persona updated: {PersonaId}", typeof(UpdatePersonaCommandHandler), request.PersonaId);

            // Build response
            var primaryRole = persona.PersonaRoles
                .Where(pr => pr.IsActive && !pr.IsExpired())
                .OrderBy(pr => pr.Priority)
                .FirstOrDefault();

            var personaDto = new PersonaDto
            {
                PersonaId = persona.PersonaId,
                TenantId = persona.TenantId,
                GroupId = persona.GroupId,
                GroupName = persona.Group?.Name,
                FirstName = persona.FirstName,
                LastName = persona.LastName,
                FullName = $"{persona.FirstName} {persona.LastName}",
                DocumentNumber = persona.DocumentNumber,
                EmployeeNumber = persona.EmployeeNumber,
                Position = persona.Position,
                PhoneNumber = persona.PhoneNumber,
                Email = persona.Email,
                Department = persona.Department,
                HasCredentials = persona.HasCredentials,
                Username = persona.Username,
                CanMarkOwnAttendance = persona.CanMarkOwnAttendance,
                HasMobileAccess = persona.HasMobileAccess,
                PrimaryRoleKey = primaryRole?.Role?.RoleKey ?? string.Empty,
                PrimaryRoleName = primaryRole?.Role?.Name ?? string.Empty,
                ActiveRoles = persona.PersonaRoles
                    .Where(pr => pr.IsActive && !pr.IsExpired())
                    .Select(pr => pr.Role?.RoleKey ?? string.Empty)
                    .Where(k => !string.IsNullOrEmpty(k))
                    .ToList(),
                EnrollmentStatus = persona.EnrollmentStatus,
                ProfilePhotoUrl = _firma.Firmar(persona.ProfilePhotoUrl),
                ThumbnailUrl = _firma.Firmar(persona.ThumbnailUrl),
                EnrolledAt = persona.EnrolledAt,
                EnrollmentMethod = persona.EnrollmentMethod,
                IsActive = persona.IsActive,
                Created = persona.Created,
                LastModified = persona.LastModified
            };

            return UpdatePersonaResult.Success(personaDto);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating persona: {PersonaId}", typeof(UpdatePersonaCommandHandler), request.PersonaId);
            return UpdatePersonaResult.Failure("Error interno del sistema al actualizar la persona");
        }
    }

    private static (string hash, string salt) HashPassword(string password)
    {
        // Generate random salt
        var saltBytes = new byte[32];
        using (var rng = RandomNumberGenerator.Create())
        {
            rng.GetBytes(saltBytes);
        }
        var salt = Convert.ToBase64String(saltBytes);

        // Hash with SHA256 (must match LoginPersonaCommandHandler.VerifyPassword)
        using var sha256 = SHA256.Create();
        var saltedPassword = password + salt;
        var bytes = Encoding.UTF8.GetBytes(saltedPassword);
        var hash = Convert.ToBase64String(sha256.ComputeHash(bytes));

        return (hash, salt);
    }
}
