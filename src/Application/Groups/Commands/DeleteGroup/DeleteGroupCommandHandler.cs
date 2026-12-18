using CleanArchitecture.Application.Common.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Application.Features.Groups.Commands.DeleteGroup;

public class DeleteGroupCommandHandler : IRequestHandler<DeleteGroupCommand, DeleteGroupResult>
{
    private readonly IApplicationDbContext _context;
    private readonly IUser _currentUserService;
    private readonly IAppLogger _logger;
    private readonly IRolePermissionService _permissionService;

    public DeleteGroupCommandHandler(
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

    public async Task<DeleteGroupResult> Handle(DeleteGroupCommand request, CancellationToken cancellationToken)
    {
        try
        {
            _logger.LogInformation("Deleting (deactivating) group {GroupId}", typeof(DeleteGroupCommandHandler), request.GroupId);

            // 1. Validar autenticación
            var currentUserId = _currentUserService.PersonaId;
            if (string.IsNullOrEmpty(currentUserId) || !Guid.TryParse(currentUserId, out var currentUserGuid))
            {
                return DeleteGroupResult.Failure("Usuario no autenticado");
            }

            var currentUser = await _context.Personas
                .FirstOrDefaultAsync(u => u.PersonaId == currentUserGuid, cancellationToken);

            if (currentUser == null)
            {
                return DeleteGroupResult.Failure("Usuario actual no encontrado");
            }

            // 2. Validar permisos
            var userRoles = await _permissionService.GetUserActiveRolesAsync(currentUserGuid);
            var canDeleteGroups = userRoles.Contains("ADMIN") || userRoles.Contains("SUPER_ADMIN");

            if (!canDeleteGroups)
            {
                return DeleteGroupResult.Failure("Solo administradores pueden eliminar grupos");
            }

            // 3. Buscar el grupo
            var group = await _context.Groups
                .FirstOrDefaultAsync(g => g.GroupId == request.GroupId, cancellationToken);

            if (group == null)
            {
                return DeleteGroupResult.Failure($"El grupo con ID {request.GroupId} no existe");
            }

            // 4. Validar que el grupo pertenece al tenant correcto
            Guid? targetTenantId = currentUser.TenantId;

            if (currentUser.TenantId != null && group.TenantId != currentUser.TenantId)
            {
                return DeleteGroupResult.Failure("No tiene permisos para eliminar este grupo");
            }

            // 5. Verificar si tiene grupos hijos activos
            var hasActiveChildren = await _context.Groups
                .AnyAsync(g => g.ParentGroupId == request.GroupId && g.IsActive, cancellationToken);

            if (hasActiveChildren)
            {
                return DeleteGroupResult.Failure("No se puede eliminar el grupo porque tiene subgrupos activos");
            }

            // 6. Soft delete - desactivar el grupo
            group.IsActive = false;

            await _context.SaveChangesAsync(cancellationToken);

            _logger.LogInformation("Group deactivated successfully: {GroupId} - {Name}",
                typeof(DeleteGroupCommandHandler), group.GroupId, group.Name);

            return DeleteGroupResult.Success(group.GroupId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting group {GroupId}",
                typeof(DeleteGroupCommandHandler), request.GroupId);
            return DeleteGroupResult.Failure("Error interno del sistema al eliminar el grupo");
        }
    }
}
