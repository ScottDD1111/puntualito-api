using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.GroupLocations.Dtos;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Application.GroupLocations.Queries.GetGroupLocations;

public class GetGroupLocationsQueryHandler : IRequestHandler<GetGroupLocationsQuery, GetGroupLocationsResult>
{
    private readonly IApplicationDbContext _context;
    private readonly IUser _currentUserService;
    private readonly IRolePermissionService _permissionService;

    public GetGroupLocationsQueryHandler(
        IApplicationDbContext context,
        IUser currentUserService,
        IRolePermissionService permissionService)
    {
        _context = context;
        _currentUserService = currentUserService;
        _permissionService = permissionService;
    }

    public async Task<GetGroupLocationsResult> Handle(GetGroupLocationsQuery request, CancellationToken cancellationToken)
    {
        try
        {
            // 1. Validar autenticación
            var currentUserId = _currentUserService.PersonaId;
            if (string.IsNullOrEmpty(currentUserId) || !Guid.TryParse(currentUserId, out var currentUserGuid))
            {
                return GetGroupLocationsResult.Failure("Usuario no autenticado");
            }

            var currentUser = await _context.Personas
                .FirstOrDefaultAsync(u => u.PersonaId == currentUserGuid, cancellationToken);

            if (currentUser == null)
            {
                return GetGroupLocationsResult.Failure("Usuario actual no encontrado");
            }

            // 2. Verificar que el grupo existe
            var group = await _context.Groups
                .FirstOrDefaultAsync(g => g.GroupId == request.GroupId, cancellationToken);

            if (group == null)
            {
                return GetGroupLocationsResult.Failure("El grupo especificado no existe");
            }

            // 3. Validar acceso al tenant
            if (currentUser.TenantId.HasValue && group.TenantId != currentUser.TenantId.Value)
            {
                return GetGroupLocationsResult.Failure("No tiene acceso a este grupo");
            }

            // 4. Obtener ubicaciones
            var query = _context.GroupLocations
                .Where(l => l.GroupId == request.GroupId);

            if (request.OnlyActive.HasValue && request.OnlyActive.Value)
            {
                query = query.Where(l => l.IsActive);
            }

            var locations = await query
                .OrderByDescending(l => l.IsDefault)
                .ThenBy(l => l.Name)
                .Select(l => new GroupLocationDto
                {
                    LocationId = l.LocationId,
                    GroupId = l.GroupId,
                    Name = l.Name,
                    Description = l.Description,
                    Latitude = l.Latitude,
                    Longitude = l.Longitude,
                    RadiusMeters = l.RadiusMeters,
                    IsActive = l.IsActive,
                    IsDefault = l.IsDefault,
                    CreatedAt = l.Created,
                    LastModifiedAt = l.LastModified
                })
                .ToListAsync(cancellationToken);

            return GetGroupLocationsResult.Success(locations);
        }
        catch (Exception)
        {
            return GetGroupLocationsResult.Failure("Error interno al obtener las ubicaciones");
        }
    }
}
