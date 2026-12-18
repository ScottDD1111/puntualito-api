using CleanArchitecture.Application.Common.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Application.Devices.Commands;

public class DeleteDeviceCommand : IRequest<DeviceResult>
{
    public Guid DeviceId { get; set; }
}

public class DeleteDeviceCommandHandler : IRequestHandler<DeleteDeviceCommand, DeviceResult>
{
    private readonly IApplicationDbContext _context;
    private readonly IUser _currentUserService;
    private readonly IAppLogger _logger;
    private readonly IRolePermissionService _permissionService;

    public DeleteDeviceCommandHandler(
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

    public async Task<DeviceResult> Handle(DeleteDeviceCommand request, CancellationToken cancellationToken)
    {
        try
        {
            _logger.LogInformation("Deleting device {DeviceId}", typeof(DeleteDeviceCommandHandler), request.DeviceId);

            // 1. Validate authentication
            var currentUserId = _currentUserService.PersonaId;
            if (string.IsNullOrEmpty(currentUserId) || !Guid.TryParse(currentUserId, out var currentUserGuid))
            {
                return DeviceResult.Failure("Usuario no autenticado");
            }

            var currentPersona = await _context.Personas
                .FirstOrDefaultAsync(p => p.PersonaId == currentUserGuid, cancellationToken);

            if (currentPersona == null)
            {
                return DeviceResult.Failure("Usuario actual no encontrado");
            }

            // 2. Validate permissions
            var userRoles = await _permissionService.GetUserActiveRolesAsync(currentUserGuid);
            var canDelete = userRoles.Contains("ADMIN") || userRoles.Contains("SUPER_ADMIN");

            if (!canDelete)
            {
                return DeviceResult.Failure("Solo administradores pueden eliminar dispositivos");
            }

            // 3. Find the device
            var device = await _context.Devices
                .FirstOrDefaultAsync(d => d.DeviceId == request.DeviceId, cancellationToken);

            if (device == null)
            {
                return DeviceResult.Failure("Dispositivo no encontrado");
            }

            // 4. Validate tenant access
            if (currentPersona.TenantId != null && currentPersona.TenantId != device.TenantId)
            {
                return DeviceResult.Failure("No tiene permisos para eliminar este dispositivo");
            }

            // 5. Soft delete (deactivate)
            device.IsActive = false;

            await _context.SaveChangesAsync(cancellationToken);

            _logger.LogInformation("Device deleted (deactivated) successfully: {DeviceId}",
                typeof(DeleteDeviceCommandHandler), device.DeviceId);

            return DeviceResult.Success(device.DeviceId, null);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting device {DeviceId}",
                typeof(DeleteDeviceCommandHandler), request.DeviceId);
            return DeviceResult.Failure("Error interno del sistema al eliminar el dispositivo");
        }
    }
}
