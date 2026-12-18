using CleanArchitecture.Application.Common.Exceptions;
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Common.Mappings;
using CleanArchitecture.Application.Common.Models;
using CleanArchitecture.Application.Personas.Dtos;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Application.Personas.Queries.GetPersonas;

public record GetPersonasQuery : IRequest<PaginatedList<PersonaDto>>
{
    public int PageNumber { get; init; } = 1;
    public int PageSize { get; init; } = 10;
    public string? SearchTerm { get; init; }
    public Guid? GroupId { get; init; }
    public Guid? EmployeeCategoryId { get; init; }
    public bool? IsActive { get; init; } = true;
    public bool? HasCredentials { get; init; }
    public string? RoleKey { get; init; }
    public string? SortBy { get; init; } = "LastName";
    public string? SortDirection { get; init; } = "ASC";

    // Para que SUPER_ADMIN pueda filtrar por tenant
    public Guid? TenantId { get; init; }
}

public class GetPersonasQueryHandler : IRequestHandler<GetPersonasQuery, PaginatedList<PersonaDto>>
{
    private readonly IApplicationDbContext _context;
    private readonly ITenantContextService _tenantContext;
    private readonly IUser _currentUser;
    private readonly IRolePermissionService _rolePermissionService;
    private readonly IFirmaDeFotos _firma;

    public GetPersonasQueryHandler(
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

    public async Task<PaginatedList<PersonaDto>> Handle(GetPersonasQuery request, CancellationToken cancellationToken)
    {
        var currentUserId = Guid.Parse(_currentUser.PersonaId
            ?? throw new UnauthorizedAccessException("User ID is required"));

        // Determinar el tenantId según el rol
        Guid? tenantId;
        var isSuperAdmin = await _rolePermissionService.HasRoleAsync(currentUserId, "SUPER_ADMIN");

        if (isSuperAdmin)
        {
            // SUPER_ADMIN puede especificar tenantId en query o ver todos
            tenantId = request.TenantId;
        }
        else
        {
            // Usuario de tenant DEBE usar su propio tenant
            var contextTenantId = _tenantContext.GetTenantId()
                ?? throw new UnauthorizedAccessException("Tenant context is required");

            tenantId = contextTenantId;

            // Ignorar el TenantId del query si no es SUPER_ADMIN (seguridad)
            if (request.TenantId.HasValue && request.TenantId.Value != tenantId)
            {
                throw new ForbiddenAccessException();
            }
        }

        // Base query filtrada por tenant
        var query = _context.Personas
            .Include(p => p.Group)
                .ThenInclude(g => g!.Mode)
            .Include(p => p.PersonaRoles.Where(pr => pr.IsActive))
                .ThenInclude(pr => pr.Role)
            .Include(p => p.EmployeeCategory)
            .AsQueryable();

        // Aplicar filtro de tenant si se especifica
        if (tenantId.HasValue)
        {
            query = query.Where(p => p.TenantId == tenantId);
        }

        // Si es LEADER, solo ver personas de sus grupos
        if (!isSuperAdmin)
        {
            var isLeader = await _rolePermissionService.IsLeaderRoleAsync(currentUserId);
            if (isLeader)
            {
                // Obtener los grupos donde el usuario es líder
                var leaderGroupIds = await _context.Groups
                    .Where(g => g.LeaderPersonaId == currentUserId && g.TenantId == tenantId)
                    .Select(g => g.GroupId)
                    .ToListAsync(cancellationToken);

                if (!leaderGroupIds.Any())
                {
                    // Si es leader pero no tiene grupos asignados, no ve nada
                    return new PaginatedList<PersonaDto>(
                        new List<PersonaDto>(),
                        0,
                        request.PageNumber,
                        request.PageSize);
                }

                query = query.Where(p => p.GroupId.HasValue && leaderGroupIds.Contains(p.GroupId.Value));
            }
        }

        // Excluir personas con rol ADMIN (no son operativas)
        if (!isSuperAdmin)
        {
            query = query.Where(p => !p.PersonaRoles.Any(pr => pr.IsActive && pr.Role.RoleKey == "ADMIN"));
        }

        // Filtros adicionales del usuario
        if (!string.IsNullOrEmpty(request.SearchTerm))
        {
            var searchTerm = request.SearchTerm.ToLower();
            query = query.Where(p =>
                p.FirstName.ToLower().Contains(searchTerm) ||
                p.LastName.ToLower().Contains(searchTerm) ||
                (p.DocumentNumber != null && p.DocumentNumber.ToLower().Contains(searchTerm)) ||
                (p.Email != null && p.Email.ToLower().Contains(searchTerm)) ||
                (p.EmployeeNumber != null && p.EmployeeNumber.ToLower().Contains(searchTerm)));
        }

        if (request.GroupId.HasValue)
        {
            query = query.Where(p => p.GroupId == request.GroupId);
        }

        if (request.EmployeeCategoryId.HasValue)
        {
            query = query.Where(p => p.EmployeeCategoryId == request.EmployeeCategoryId);
        }

        if (request.IsActive.HasValue)
        {
            query = query.Where(p => p.IsActive == request.IsActive);
        }

        if (request.HasCredentials.HasValue)
        {
            query = query.Where(p => p.HasCredentials == request.HasCredentials);
        }

        if (!string.IsNullOrEmpty(request.RoleKey))
        {
            query = query.Where(p => p.PersonaRoles.Any(pr => pr.IsActive && pr.Role.RoleKey == request.RoleKey));
        }

        // Ordenamiento
        query = request.SortBy?.ToLower() switch
        {
            "firstname" => request.SortDirection == "DESC"
                ? query.OrderByDescending(p => p.FirstName)
                : query.OrderBy(p => p.FirstName),
            "documentnumber" => request.SortDirection == "DESC"
                ? query.OrderByDescending(p => p.DocumentNumber)
                : query.OrderBy(p => p.DocumentNumber),
            "email" => request.SortDirection == "DESC"
                ? query.OrderByDescending(p => p.Email)
                : query.OrderBy(p => p.Email),
            "group" => request.SortDirection == "DESC"
                ? query.OrderByDescending(p => p.Group!.Name)
                : query.OrderBy(p => p.Group!.Name),
            "created" => request.SortDirection == "DESC"
                ? query.OrderByDescending(p => p.Created)
                : query.OrderBy(p => p.Created),
            _ => request.SortDirection == "DESC"
                ? query.OrderByDescending(p => p.LastName)
                : query.OrderBy(p => p.LastName)
        };

        // Obtener grupos donde las personas son Director o Líder (filtrado por tenant)
        var groupsQuery = _context.Groups.AsQueryable();
        if (tenantId.HasValue)
        {
            groupsQuery = groupsQuery.Where(g => g.TenantId == tenantId.Value);
        }

        var directorGroupsLookup = await groupsQuery
            .GroupBy(g => g.DirectorPersonaId)
            .Select(g => new { PersonaId = g.Key, GroupName = g.First().Name })
            .ToDictionaryAsync(x => x.PersonaId, x => x.GroupName, cancellationToken);

        var leaderGroupsLookup = await groupsQuery
            .Where(g => g.LeaderPersonaId != null)
            .GroupBy(g => g.LeaderPersonaId!.Value)
            .Select(g => new { PersonaId = g.Key, GroupName = g.First().Name })
            .ToDictionaryAsync(x => x.PersonaId, x => x.GroupName, cancellationToken);

        var result = await query
            .Select(p => new PersonaDto
            {
                PersonaId = p.PersonaId,
                TenantId = p.TenantId,
                GroupId = p.GroupId,
                GroupName = p.Group != null ? p.Group.Name : null,
                FirstName = p.FirstName,
                LastName = p.LastName,
                FullName = p.FirstName + " " + p.LastName,
                DocumentNumber = p.DocumentNumber,
                EmployeeNumber = p.EmployeeNumber,
                Position = p.Position,
                PhoneNumber = p.PhoneNumber,
                Email = p.Email,
                Department = p.Department,
                EmployeeCategoryId = p.EmployeeCategoryId,
                EmployeeCategoryName = p.EmployeeCategory != null ? p.EmployeeCategory.Name : null,
                EmployeeCategoryCode = p.EmployeeCategory != null ? p.EmployeeCategory.Code : null,
                HasCredentials = p.HasCredentials,
                Username = p.Username,
                CanMarkOwnAttendance = p.CanMarkOwnAttendance,
                HasMobileAccess = p.HasMobileAccess,
                PrimaryRoleKey = p.PersonaRoles
                    .Where(pr => pr.IsActive)
                    .OrderBy(pr => pr.Priority)
                    .Select(pr => pr.Role.RoleKey)
                    .FirstOrDefault() ?? string.Empty,
                PrimaryRoleName = p.PersonaRoles
                    .Where(pr => pr.IsActive)
                    .OrderBy(pr => pr.Priority)
                    .Select(pr => pr.Role.Name)
                    .FirstOrDefault() ?? string.Empty,
                ActiveRoles = p.PersonaRoles
                    .Where(pr => pr.IsActive)
                    .Select(pr => pr.Role.RoleKey)
                    .ToList(),
                EnrollmentStatus = p.EnrollmentStatus,
                ProfilePhotoUrl = p.ProfilePhotoUrl,
                ThumbnailUrl = p.ThumbnailUrl,
                EnrolledAt = p.EnrolledAt,
                EnrollmentMethod = p.EnrollmentMethod,
                IsActive = p.IsActive,
                Created = p.Created,
                LastModified = p.LastModified,
                GroupModeKey = p.Group != null && p.Group.Mode != null ? p.Group.Mode.ModeKey : null,
                GroupModeName = p.Group != null && p.Group.Mode != null ? p.Group.Mode.Name : null
            })
            .PaginatedListAsync(request.PageNumber, request.PageSize);

        // Aplicar grupo de Director/Líder si no tiene grupo directo
        foreach (var persona in result.Items)
        {
            if (string.IsNullOrEmpty(persona.GroupName))
            {
                // Verificar si es Director de algún grupo
                if (directorGroupsLookup.TryGetValue(persona.PersonaId, out var directorGroupName))
                {
                    persona.GroupName = directorGroupName;
                }
                // Si no es Director, verificar si es Líder
                else if (leaderGroupsLookup.TryGetValue(persona.PersonaId, out var leaderGroupName))
                {
                    persona.GroupName = leaderGroupName;
                }
            }
        }

        // Las fotos se firman DESPUES de materializar: adentro del Select la consulta la
        // traduce EF a SQL y no puede llamar codigo nuestro. Ver IFirmaDeFotos.
        foreach (var persona in result.Items)
        {
            persona.ProfilePhotoUrl = _firma.Firmar(persona.ProfilePhotoUrl);
            persona.ThumbnailUrl = _firma.Firmar(persona.ThumbnailUrl);
        }

        return result;
    }
}
