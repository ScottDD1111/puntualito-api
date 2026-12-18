using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Common.Mappings;
using CleanArchitecture.Application.Common.Models;
using CleanArchitecture.Application.Tenants.Dtos;
using CleanArchitecture.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using CleanArchitecture.Application.Common.Exceptions;

namespace CleanArchitecture.Application.Features.Tenants.Queries.GetTenants;

public record GetTenantsQuery : IRequest<PaginatedList<TenantListDto>>
{
    public int PageNumber { get; init; } = 1;
    public int PageSize { get; init; } = 10;
    public string? SearchTerm { get; init; }
    public IndustryType? Industry { get; init; }
    public bool? IsActive { get; init; } = true;
    public string? SortBy { get; init; } = "Name";
    public string? SortDirection { get; init; } = "ASC";
}

public class GetTenantsQueryHandler : IRequestHandler<GetTenantsQuery, PaginatedList<TenantListDto>>
{
    private readonly IApplicationDbContext _context;
    private readonly IRolePermissionService _permissionService;
    private readonly IUser _currentUserService;

    public GetTenantsQueryHandler(
        IApplicationDbContext context,
        IRolePermissionService permissionService,
        IUser currentUserService)
    {
        _context = context;
        _permissionService = permissionService;
        _currentUserService = currentUserService;
    }

    public async Task<PaginatedList<TenantListDto>> Handle(GetTenantsQuery request, CancellationToken cancellationToken)
    {
        // Solo SUPER_ADMIN puede ver todos los tenants
        await ValidatePermissionsAsync();

        // Construir query base
        var query = BuildBaseQuery();

        // Aplicar filtros
        query = ApplyFilters(query, request);

        // Aplicar ordenamiento
        query = ApplySorting(query, request);

        // Proyectar a DTO
        var projectedQuery = query.Select(t => new TenantListDto
        {
            TenantId = t.TenantId,
            TenantCode = t.TenantCode,
            Name = t.Name,
            Industry = t.Industry,
            IsActive = t.IsActive,
            MaxUsers = t.MaxUsers,
            MaxPersons = t.MaxPersons,
            EnabledModesCount = t.TenantModes != null ? t.TenantModes.Count(tm => tm.IsEnabled) : 0,
            Created = t.Created.DateTime
        });

        return await PaginatedList<TenantListDto>.CreateAsync(
            projectedQuery.AsNoTracking(),
            request.PageNumber,
            request.PageSize);
    }

    private async Task ValidatePermissionsAsync()
    {
        var currentUserId = _currentUserService.PersonaId;
        if (string.IsNullOrEmpty(currentUserId) || !Guid.TryParse(currentUserId, out var userGuid))
        {
            throw new UnauthorizedAccessException("Usuario no autenticado");
        }

        // Verificar que el usuario sea SUPER_ADMIN
        var user = await _context.Personas
            .Include(u => u.PersonaRoles!)
            .ThenInclude(ur => ur.Role)
            .FirstOrDefaultAsync(u => u.PersonaId == userGuid);

        if (user == null)
        {
            throw new UnauthorizedAccessException("Usuario no encontrado");
        }

        // Manejar posible null en UserRoles
        var isSuperAdmin = user.PersonaRoles != null && user.PersonaRoles
            .Any(ur => ur.IsActive &&
                      !ur.IsExpired() &&
                      ur.Role != null &&
                      ur.Role.RoleKey == "SUPER_ADMIN");

        if (!isSuperAdmin)
        {
            throw new ForbiddenAccessException("Solo SUPER_ADMIN puede ver todos los tenants");
        }
    }

    private IQueryable<Domain.Entities.Tenant> BuildBaseQuery()
    {
        return _context.Tenants
            .Include(t => t.TenantModes)
            .AsQueryable();
    }

    private static IQueryable<Domain.Entities.Tenant> ApplyFilters(
        IQueryable<Domain.Entities.Tenant> query,
        GetTenantsQuery request)
    {
        if (!string.IsNullOrEmpty(request.SearchTerm))
        {
            var searchTerm = request.SearchTerm.ToLower();
            query = query.Where(t =>
                t.TenantCode.ToLower().Contains(searchTerm) ||
                t.Name.ToLower().Contains(searchTerm));
        }

        if (request.Industry.HasValue)
        {
            query = query.Where(t => t.Industry == request.Industry);
        }

        if (request.IsActive.HasValue)
        {
            query = query.Where(t => t.IsActive == request.IsActive);
        }

        return query;
    }

    private static IQueryable<Domain.Entities.Tenant> ApplySorting(
        IQueryable<Domain.Entities.Tenant> query,
        GetTenantsQuery request)
    {
        var isDescending = request.SortDirection?.ToUpper() == "DESC";

        return request.SortBy?.ToLower() switch
        {
            "tenantcode" => isDescending
                ? query.OrderByDescending(t => t.TenantCode)
                : query.OrderBy(t => t.TenantCode),
            "industry" => isDescending
                ? query.OrderByDescending(t => t.Industry)
                : query.OrderBy(t => t.Industry),
            "created" => isDescending
                ? query.OrderByDescending(t => t.Created)
                : query.OrderBy(t => t.Created),
            _ => isDescending
                ? query.OrderByDescending(t => t.Name)
                : query.OrderBy(t => t.Name)
        };
    }
}

