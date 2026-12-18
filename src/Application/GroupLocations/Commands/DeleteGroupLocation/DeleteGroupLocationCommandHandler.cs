using CleanArchitecture.Application.Common.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Application.GroupLocations.Commands.DeleteGroupLocation;

public class DeleteGroupLocationCommandHandler : IRequestHandler<DeleteGroupLocationCommand, DeleteGroupLocationResult>
{
    private readonly IApplicationDbContext _context;
    private readonly IUser _currentUserService;
    private readonly IAppLogger _logger;
    private readonly IRolePermissionService _permissionService;

    public DeleteGroupLocationCommandHandler(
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

    public async Task<DeleteGroupLocationResult> Handle(DeleteGroupLocationCommand request, CancellationToken cancellationToken)
    {
        try
        {
            _logger.LogInformation("Deleting location {LocationId}", typeof(DeleteGroupLocationCommandHandler), request.LocationId);

            // 1. Validar autenticación
            var currentUserId = _currentUserService.PersonaId;
            if (string.IsNullOrEmpty(currentUserId) || !Guid.TryParse(currentUserId, out var currentUserGuid))
            {
                return DeleteGroupLocationResult.Failure("Usuario no autenticado");
            }

            var currentUser = await _context.Personas
                .Include(u => u.Tenant)
                .FirstOrDefaultAsync(u => u.PersonaId == currentUserGuid, cancellationToken);

            if (currentUser == null)
            {
                return DeleteGroupLocationResult.Failure("Usuario actual no encontrado");
            }

            // 2. Obtener la ubicación
            var location = await _context.GroupLocations
                .FirstOrDefaultAsync(l => l.LocationId == request.LocationId, cancellationToken);

            if (location == null)
            {
                return DeleteGroupLocationResult.Failure("La ubicación especificada no existe");
            }

            // 3. Validar que el GroupId coincida
            if (location.GroupId != request.GroupId)
            {
                return DeleteGroupLocationResult.Failure("La ubicación no pertenece al grupo especificado");
            }

            // 4. Obtener el grupo para validar permisos
            var group = await _context.Groups
                .FirstOrDefaultAsync(g => g.GroupId == request.GroupId, cancellationToken);

            if (group == null)
            {
                return DeleteGroupLocationResult.Failure("El grupo especificado no existe");
            }

            // 5. Validar permisos
            var userRoles = await _permissionService.GetUserActiveRolesAsync(currentUserGuid);
            var isAdmin = userRoles.Contains("ADMIN") || userRoles.Contains("SUPER_ADMIN");
            var isDirectorOfGroup = group.DirectorPersonaId == currentUserGuid;

            if (!isAdmin && !isDirectorOfGroup)
            {
                return DeleteGroupLocationResult.Failure("No tiene permisos para eliminar ubicaciones de este grupo");
            }

            // Validar tenant
            if (currentUser.TenantId.HasValue && group.TenantId != currentUser.TenantId.Value)
            {
                return DeleteGroupLocationResult.Failure("No tiene permisos para modificar grupos de otra organización");
            }

            // 6. Eliminar la ubicación
            _context.GroupLocations.Remove(location);
            await _context.SaveChangesAsync(cancellationToken);

            _logger.LogInformation("Location deleted successfully: {LocationId}",
                typeof(DeleteGroupLocationCommandHandler), request.LocationId);

            return DeleteGroupLocationResult.Success();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting location {LocationId}",
                typeof(DeleteGroupLocationCommandHandler), request.LocationId);
            return DeleteGroupLocationResult.Failure("Error interno del sistema al eliminar la ubicación");
        }
    }
}
