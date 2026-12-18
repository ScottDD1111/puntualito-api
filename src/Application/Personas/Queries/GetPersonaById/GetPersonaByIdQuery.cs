using CleanArchitecture.Application.Common.Exceptions;
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Personas.Dtos;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Application.Personas.Queries.GetPersonaById;

public record GetPersonaByIdQuery(Guid PersonaId) : IRequest<PersonaDetailsDto>;

public class GetPersonaByIdQueryHandler : IRequestHandler<GetPersonaByIdQuery, PersonaDetailsDto>
{
    private readonly IApplicationDbContext _context;
    private readonly ITenantContextService _tenantContext;
    private readonly IUser _currentUser;
    private readonly IRolePermissionService _rolePermissionService;
    private readonly IFirmaDeFotos _firma;

    public GetPersonaByIdQueryHandler(
        IApplicationDbContext context,
        ITenantContextService tenantContext,
        IUser currentUser,
        IRolePermissionService rolePermissionService,
        IFirmaDeFotos firma)
    {
        _context = context;
        _tenantContext = tenantContext;
        _currentUser = currentUser;
        _rolePermissionService = rolePermissionService;
        _firma = firma;
    }

    public async Task<PersonaDetailsDto> Handle(GetPersonaByIdQuery request, CancellationToken cancellationToken)
    {
        var currentUserId = Guid.Parse(_currentUser.PersonaId
            ?? throw new UnauthorizedAccessException("User ID is required"));

        var isSuperAdmin = await _rolePermissionService.HasRoleAsync(currentUserId, "SUPER_ADMIN");

        // Get persona with all related data
        var persona = await _context.Personas
            .Include(p => p.Tenant)
            .Include(p => p.Group)
                .ThenInclude(g => g!.Mode)
            .Include(p => p.Manager)
            .Include(p => p.PersonaRoles.Where(pr => pr.IsActive))
                .ThenInclude(pr => pr.Role)
            .FirstOrDefaultAsync(p => p.PersonaId == request.PersonaId, cancellationToken);

        if (persona == null)
        {
            throw new NotFoundException("Persona", request.PersonaId.ToString());
        }

        // Security: Validate tenant access
        if (!isSuperAdmin)
        {
            var tenantId = _tenantContext.GetTenantId()
                ?? throw new UnauthorizedAccessException("Tenant context is required");

            if (persona.TenantId != tenantId)
            {
                throw new ForbiddenAccessException();
            }

            // If LEADER, verify persona belongs to their group
            var isLeader = await _rolePermissionService.IsLeaderRoleAsync(currentUserId);
            if (isLeader && persona.GroupId.HasValue)
            {
                var canAccessGroup = await _context.Groups
                    .AnyAsync(g => g.GroupId == persona.GroupId
                                && g.LeaderPersonaId == currentUserId
                                && g.TenantId == tenantId,
                            cancellationToken);

                if (!canAccessGroup)
                {
                    throw new ForbiddenAccessException();
                }
            }
        }

        // Get assigned groups (for directors/leaders)
        var assignedGroups = new List<AssignedGroupDto>();
        var personaRoles = persona.PersonaRoles
            .Where(pr => pr.IsActive)
            .Select(pr => pr.Role?.RoleKey)
            .Where(k => k != null)
            .ToList();

        if (personaRoles.Any(r => r is "DIRECTOR" or "ADMIN" or "LEADER"))
        {
            // Groups where this persona is director
            var directedGroups = await _context.Groups
                .Include(g => g.Mode)
                .Where(g => g.DirectorPersonaId == persona.PersonaId && g.IsActive)
                .Select(g => new AssignedGroupDto
                {
                    GroupId = g.GroupId,
                    GroupName = g.Name,
                    ModeKey = g.Mode != null ? g.Mode.ModeKey : null,
                    ModeName = g.Mode != null ? g.Mode.Name : null,
                    AssignmentType = "DIRECTOR",
                    MemberCount = _context.Personas.Count(p => p.GroupId == g.GroupId && p.IsActive),
                    IsActive = g.IsActive
                })
                .ToListAsync(cancellationToken);

            assignedGroups.AddRange(directedGroups);

            // Groups where this persona is leader
            var ledGroups = await _context.Groups
                .Include(g => g.Mode)
                .Where(g => g.LeaderPersonaId == persona.PersonaId && g.IsActive)
                .Select(g => new AssignedGroupDto
                {
                    GroupId = g.GroupId,
                    GroupName = g.Name,
                    ModeKey = g.Mode != null ? g.Mode.ModeKey : null,
                    ModeName = g.Mode != null ? g.Mode.Name : null,
                    AssignmentType = "LEADER",
                    MemberCount = _context.Personas.Count(p => p.GroupId == g.GroupId && p.IsActive),
                    IsActive = g.IsActive
                })
                .ToListAsync(cancellationToken);

            assignedGroups.AddRange(ledGroups);
        }

        // Build active roles list
        var activeRolesList = persona.PersonaRoles
            .Where(pr => pr.IsActive && pr.Role != null)
            .OrderBy(pr => pr.Priority)
            .Select(pr => new PersonaRoleDto
            {
                PersonaRoleId = pr.PersonaRoleId,
                RoleId = pr.RoleId,
                RoleKey = pr.Role!.RoleKey,
                RoleName = pr.Role.Name,
                Priority = pr.Priority,
                AssignedAt = pr.AssignedAt,
                ExpiresAt = pr.ExpiresAt,
                IsActive = pr.IsActive
            })
            .ToList();

        var primaryRole = activeRolesList.FirstOrDefault();

        return new PersonaDetailsDto
        {
            PersonaId = persona.PersonaId,
            TenantId = persona.TenantId,
            TenantName = persona.Tenant?.Name,

            // External IDs
            ExternalId = persona.ExternalId,
            EmployeeNumber = persona.EmployeeNumber,

            // Personal data
            FirstName = persona.FirstName,
            LastName = persona.LastName,
            FullName = $"{persona.FirstName} {persona.LastName}",
            DocumentNumber = persona.DocumentNumber,
            Position = persona.Position,
            PhoneNumber = persona.PhoneNumber,

            // Organizational
            GroupId = persona.GroupId,
            GroupName = persona.Group?.Name,
            ManagerId = persona.ManagerId,
            ManagerName = persona.Manager != null ? $"{persona.Manager.FirstName} {persona.Manager.LastName}" : null,
            Department = persona.Department,
            CostCenter = persona.CostCenter,

            // Employment
            EmploymentType = persona.EmploymentType,
            StartDate = persona.StartDate,
            TerminationDate = persona.TerminationDate,

            // Localization
            Locale = persona.Locale,
            Timezone = persona.Timezone,

            // Credentials
            HasCredentials = persona.HasCredentials,
            Email = persona.Email,
            Username = persona.Username,
            LastLoginAt = persona.LastLoginAt,

            // Access control
            CanMarkOwnAttendance = persona.CanMarkOwnAttendance,
            HasMobileAccess = persona.HasMobileAccess,

            // Enrollment
            EnrollmentStatus = persona.EnrollmentStatus,
            ProfilePhotoUrl = _firma.Firmar(persona.ProfilePhotoUrl),
            ThumbnailUrl = _firma.Firmar(persona.ThumbnailUrl),
            EnrollmentMethod = persona.EnrollmentMethod,
            EnrolledAt = persona.EnrolledAt,

            // Roles
            PrimaryRoleKey = primaryRole?.RoleKey ?? string.Empty,
            PrimaryRoleName = primaryRole?.RoleName ?? string.Empty,
            ActiveRoles = activeRolesList,
            AssignedGroups = assignedGroups,

            // Group mode
            GroupModeKey = persona.Group?.Mode?.ModeKey,
            GroupModeName = persona.Group?.Mode?.Name,

            // Status
            IsActive = persona.IsActive,
            Created = persona.Created,
            LastModified = persona.LastModified,

            // Extensibility
            Metadata = persona.Metadata
        };
    }
}
