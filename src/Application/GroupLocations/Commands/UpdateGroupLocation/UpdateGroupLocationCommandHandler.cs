using CleanArchitecture.Application.Common.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Application.GroupLocations.Commands.UpdateGroupLocation;

public class UpdateGroupLocationCommandHandler : IRequestHandler<UpdateGroupLocationCommand, UpdateGroupLocationResult>
{
    private readonly IApplicationDbContext _context;
    private readonly IUser _currentUserService;
    private readonly IAppLogger _logger;
    private readonly IRolePermissionService _permissionService;

    public UpdateGroupLocationCommandHandler(
        IApplicationDbContext context,
        IUser currentUserService,
        IAppLogger logger,
        IRolePermissionService permissionService)
    {
        _context = context;
        _currentUserService = currentUserService;
        _logger = logger;
        _permissionService = permissionService;
    }

    public async Task<UpdateGroupLocationResult> Handle(UpdateGroupLocationCommand request, CancellationToken cancellationToken)
    {
        try
        {
            _logger.LogInformation("Updating location {LocationId}", typeof(UpdateGroupLocationCommandHandler), request.LocationId);

            // 1. Validar autenticación
            var currentUserId = _currentUserService.PersonaId;
            if (string.IsNullOrEmpty(currentUserId) || !Guid.TryParse(currentUserId, out var currentUserGuid))
            {
                return UpdateGroupLocationResult.Failure("Usuario no autenticado");
            }

            var currentUser = await _context.Personas
                .Include(u => u.Tenant)
                .FirstOrDefaultAsync(u => u.PersonaId == currentUserGuid, cancellationToken);

            if (currentUser == null)
            {
                return UpdateGroupLocationResult.Failure("Usuario actual no encontrado");
            }

            // 2. Obtener la ubicación existente
            var location = await _context.GroupLocations
                .FirstOrDefaultAsync(l => l.LocationId == request.LocationId, cancellationToken);

            if (location == null)
            {
                return UpdateGroupLocationResult.Failure("La ubicación especificada no existe");
            }

            // 3. Validar que el GroupId coincida
            if (location.GroupId != request.GroupId)
            {
                return UpdateGroupLocationResult.Failure("La ubicación no pertenece al grupo especificado");
            }

            // 4. Obtener el grupo para validar permisos
            var group = await _context.Groups
                .FirstOrDefaultAsync(g => g.GroupId == request.GroupId, cancellationToken);

            if (group == null)
            {
                return UpdateGroupLocationResult.Failure("El grupo especificado no existe");
            }

            // 5. Validar permisos
            var userRoles = await _permissionService.GetUserActiveRolesAsync(currentUserGuid);
            var isAdmin = userRoles.Contains("ADMIN") || userRoles.Contains("SUPER_ADMIN");
            var isDirectorOfGroup = group.DirectorPersonaId == currentUserGuid;

            if (!isAdmin && !isDirectorOfGroup)
            {
                return UpdateGroupLocationResult.Failure("No tiene permisos para modificar ubicaciones de este grupo");
            }

            // Validar tenant
            if (currentUser.TenantId.HasValue && group.TenantId != currentUser.TenantId.Value)
            {
                return UpdateGroupLocationResult.Failure("No tiene permisos para modificar grupos de otra organización");
            }

            // 6. Validar nombre único (excluyendo la ubicación actual)
            var existingLocation = await _context.GroupLocations
                .FirstOrDefaultAsync(l => l.GroupId == request.GroupId &&
                                         l.LocationId != request.LocationId &&
                                         l.Name.ToLower() == request.Name.ToLower(),
                                    cancellationToken);

            if (existingLocation != null)
            {
                return UpdateGroupLocationResult.Failure($"Ya existe otra ubicación con el nombre '{request.Name}' en este grupo");
            }

            // 7. Si se marca como default, desmarcar otras
            if (request.IsDefault && !location.IsDefault)
            {
                var existingDefaults = await _context.GroupLocations
                    .Where(l => l.GroupId == request.GroupId && l.IsDefault && l.LocationId != request.LocationId)
                    .ToListAsync(cancellationToken);

                foreach (var loc in existingDefaults)
                {
                    loc.IsDefault = false;
                }
            }

            // 8. Actualizar la ubicación
            location.Name = request.Name.Trim();
            location.Description = request.Description?.Trim();
            location.Latitude = request.Latitude;
            location.Longitude = request.Longitude;
            location.RadiusMeters = request.RadiusMeters > 0 ? request.RadiusMeters : 100;
            location.IsActive = request.IsActive;
            location.IsDefault = request.IsDefault;

            await _context.SaveChangesAsync(cancellationToken);

            _logger.LogInformation("Location updated successfully: {LocationId}",
                typeof(UpdateGroupLocationCommandHandler), request.LocationId);

            return UpdateGroupLocationResult.Success();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating location {LocationId}",
                typeof(UpdateGroupLocationCommandHandler), request.LocationId);
            return UpdateGroupLocationResult.Failure("Error interno del sistema al actualizar la ubicación");
        }
    }
}
