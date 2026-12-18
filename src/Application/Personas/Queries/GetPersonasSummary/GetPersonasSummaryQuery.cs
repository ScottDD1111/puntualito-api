using CleanArchitecture.Application.Common.Exceptions;
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Personas.Dtos;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Application.Personas.Queries.GetPersonasSummary;

/// <summary>
/// Lightweight query for dropdowns and autocomplete.
/// Returns minimal data for better performance.
/// </summary>
public record GetPersonasSummaryQuery : IRequest<List<PersonaSummaryDto>>
{
    public Guid? GroupId { get; init; }
    public string? RoleKey { get; init; }
    public bool? HasCredentials { get; init; }
    public bool? CanMarkOwnAttendance { get; init; }
    public bool OnlyActive { get; init; } = true;
    public string? SearchTerm { get; init; }
    public int Limit { get; init; } = 50;

    // Para que SUPER_ADMIN pueda filtrar por tenant
    public Guid? TenantId { get; init; }
}

public class GetPersonasSummaryQueryHandler : IRequestHandler<GetPersonasSummaryQuery, List<PersonaSummaryDto>>
{
    private readonly IApplicationDbContext _context;
    private readonly ITenantContextService _tenantContext;
    private readonly IUser _currentUser;
    private readonly IRolePermissionService _rolePermissionService;
    private readonly IFirmaDeFotos _firma;

    public GetPersonasSummaryQueryHandler(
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

    public async Task<List<PersonaSummaryDto>> Handle(GetPersonasSummaryQuery request, CancellationToken cancellationToken)
    {
        var currentUserId = Guid.Parse(_currentUser.PersonaId
            ?? throw new UnauthorizedAccessException("User ID is required"));

        // Determinar el tenantId según el rol
        Guid? tenantId;
        var isSuperAdmin = await _rolePermissionService.HasRoleAsync(currentUserId, "SUPER_ADMIN");

        if (isSuperAdmin)
        {
            tenantId = request.TenantId;
        }
        else
        {
            var contextTenantId = _tenantContext.GetTenantId()
                ?? throw new UnauthorizedAccessException("Tenant context is required");

            tenantId = contextTenantId;

            if (request.TenantId.HasValue && request.TenantId.Value != tenantId)
            {
                throw new ForbiddenAccessException();
            }
        }

        // Base query
        var query = _context.Personas
            .Include(p => p.Group)
            .Include(p => p.PersonaRoles.Where(pr => pr.IsActive))
                .ThenInclude(pr => pr.Role)
            .AsQueryable();

        // Apply tenant filter
        if (tenantId.HasValue)
        {
            query = query.Where(p => p.TenantId == tenantId);
        }

        // Apply active filter
        if (request.OnlyActive)
        {
            query = query.Where(p => p.IsActive);
        }

        // Si es LEADER, solo ver personas de sus grupos
        if (!isSuperAdmin)
        {
            var isLeader = await _rolePermissionService.IsLeaderRoleAsync(currentUserId);
            if (isLeader)
            {
                var leaderGroupIds = await _context.Groups
                    .Where(g => g.LeaderPersonaId == currentUserId && g.TenantId == tenantId)
                    .Select(g => g.GroupId)
                    .ToListAsync(cancellationToken);

                if (!leaderGroupIds.Any())
                {
                    return new List<PersonaSummaryDto>();
                }

                query = query.Where(p => p.GroupId.HasValue && leaderGroupIds.Contains(p.GroupId.Value));
            }
        }

        // Apply filters
        if (request.GroupId.HasValue)
        {
            query = query.Where(p => p.GroupId == request.GroupId);
        }

        if (request.HasCredentials.HasValue)
        {
            query = query.Where(p => p.HasCredentials == request.HasCredentials);
        }

        if (request.CanMarkOwnAttendance.HasValue)
        {
            query = query.Where(p => p.CanMarkOwnAttendance == request.CanMarkOwnAttendance);
        }

        if (!string.IsNullOrEmpty(request.RoleKey))
        {
            query = query.Where(p => p.PersonaRoles.Any(pr => pr.IsActive && pr.Role.RoleKey == request.RoleKey));
        }

        if (!string.IsNullOrEmpty(request.SearchTerm))
        {
            var searchTerm = request.SearchTerm.ToLower();
            query = query.Where(p =>
                p.FirstName.ToLower().Contains(searchTerm) ||
                p.LastName.ToLower().Contains(searchTerm) ||
                (p.Email != null && p.Email.ToLower().Contains(searchTerm)));
        }

        var resumen = await query
            .OrderBy(p => p.LastName)
            .ThenBy(p => p.FirstName)
            .Take(request.Limit)
            .Select(p => new PersonaSummaryDto
            {
                PersonaId = p.PersonaId,
                FullName = p.FirstName + " " + p.LastName,
                Email = p.Email,
                ThumbnailUrl = p.ThumbnailUrl,
                GroupId = p.GroupId,
                GroupName = p.Group != null ? p.Group.Name : null,
                PrimaryRoleKey = p.PersonaRoles
                    .Where(pr => pr.IsActive)
                    .OrderBy(pr => pr.Priority)
                    .Select(pr => pr.Role.RoleKey)
                    .FirstOrDefault(),
                IsActive = p.IsActive
            })
            .ToListAsync(cancellationToken);

        // Firmadas DESPUES de materializar: adentro del Select, EF traduce a SQL y no puede
        // llamar codigo nuestro. Ver IFirmaDeFotos.
        foreach (var r in resumen)
        {
            r.ThumbnailUrl = _firma.Firmar(r.ThumbnailUrl);
        }

        return resumen;
    }
}
