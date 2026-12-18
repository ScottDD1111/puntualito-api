using CleanArchitecture.Application.Common.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Application.Devices.Commands;

public class UpdateDeviceCommand : IRequest<DeviceResult>
{
    public Guid DeviceId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string PhysicalDeviceId { get; set; } = string.Empty;
    public string DeviceType { get; set; } = "BIOMETRIC_TERMINAL";
    public Guid? GroupId { get; set; }
    public decimal? GeoLat { get; set; }
    public decimal? GeoLng { get; set; }
    public string? Timezone { get; set; }
    public string? ApiKey { get; set; }
    public string? Description { get; set; }
    public bool IsActive { get; set; } = true;
}

public class UpdateDeviceCommandHandler : IRequestHandler<UpdateDeviceCommand, DeviceResult>
{
    private readonly IApplicationDbContext _context;
    private readonly IUser _currentUserService;
    private readonly IAppLogger _logger;
    private readonly IRolePermissionService _permissionService;

    private const string WebhookBaseUrl = "https://puntualito-backend-a5cqfrd9ahe7c7h8.canadacentral-01.azurewebsites.net/api/webhook/iclock/cdata";

    public UpdateDeviceCommandHandler(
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

    public async Task<DeviceResult> Handle(UpdateDeviceCommand request, CancellationToken cancellationToken)
    {
        try
        {
            _logger.LogInformation("Updating device {DeviceId}", typeof(UpdateDeviceCommandHandler), request.DeviceId);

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
            var canUpdate = userRoles.Contains("ADMIN") || userRoles.Contains("SUPER_ADMIN");

            if (!canUpdate)
            {
                return DeviceResult.Failure("Solo administradores pueden actualizar dispositivos");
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
                return DeviceResult.Failure("No tiene permisos para modificar este dispositivo");
            }

            // 5. Si cambia el numero de serie, no se puede pisar a otro.
            //
            // GLOBAL, sin filtrar por empresa, por lo mismo que en CreateDeviceCommand:
            // AK_Devices_PhysicalDeviceId es una clave alternativa de toda la tabla. Filtrando
            // por tenant, un serie ya usado en OTRA empresa no aparecia y el SaveChanges moria
            // con 2627; el catch generico de mas abajo lo convertia en
            // "Error interno del sistema al actualizar el dispositivo", sin decir nunca que el
            // problema era el numero de serie repetido.
            if (request.PhysicalDeviceId != device.PhysicalDeviceId)
            {
                var existingDevice = await _context.Devices
                    .FirstOrDefaultAsync(d => d.PhysicalDeviceId == request.PhysicalDeviceId &&
                                              d.DeviceId != request.DeviceId, cancellationToken);

                if (existingDevice != null)
                {
                    // Mismo criterio que en el alta: si el choque es en su propia empresa el
                    // admin puede ir a buscarlo; si es en otra, no se dice en cual.
                    return DeviceResult.Failure(existingDevice.TenantId == device.TenantId
                        ? $"Ya existe un dispositivo con el número de serie '{request.PhysicalDeviceId}' en esta organización"
                        : $"El número de serie '{request.PhysicalDeviceId}' ya está registrado en el sistema. Si creés que es un error, escribinos.");
                }
            }

            // 6. Validate GroupId if provided
            string? groupName = null;
            if (request.GroupId.HasValue)
            {
                var group = await _context.Groups
                    .FirstOrDefaultAsync(g => g.GroupId == request.GroupId.Value &&
                                             g.TenantId == device.TenantId &&
                                             !g.Archived, cancellationToken);
                if (group == null)
                {
                    return DeviceResult.Failure("El grupo especificado no existe o no pertenece a esta organización");
                }
                groupName = group.Name;
            }

            // 7. Update the device
            device.Name = request.Name;
            device.PhysicalDeviceId = request.PhysicalDeviceId;
            device.DeviceType = request.DeviceType;
            device.GroupId = request.GroupId;
            device.GeoLat = request.GeoLat;
            device.GeoLng = request.GeoLng;
            device.Timezone = request.Timezone;
            device.Description = request.Description;
            device.IsActive = request.IsActive;

            // Only update ApiKey if provided
            if (!string.IsNullOrWhiteSpace(request.ApiKey))
            {
                device.ApiKey = request.ApiKey;
            }

            await _context.SaveChangesAsync(cancellationToken);

            _logger.LogInformation("Device updated successfully: {DeviceId}",
                typeof(UpdateDeviceCommandHandler), device.DeviceId);

            // 8. Prepare response
            var dto = new DeviceDetailDto
            {
                DeviceId = device.DeviceId,
                TenantId = device.TenantId,
                PhysicalDeviceId = device.PhysicalDeviceId,
                Name = device.Name,
                Description = device.Description,
                DeviceType = device.DeviceType,
                IsActive = device.IsActive,
                GeoLat = device.GeoLat,
                GeoLng = device.GeoLng,
                ApiKey = device.ApiKey,
                Timezone = device.Timezone,
                GroupId = device.GroupId,
                GroupName = groupName,
                LastSyncAt = device.LastSyncAt,
                ClockSkewSeconds = device.ClockSkewSeconds,
                ClockSkewDetected = device.ClockSkewDetected,
                LastSeen = device.LastSeen,
                Platform = device.Platform,
                Model = device.Model,
                RequiresBiometric = device.RequiresBiometric,
                SupportsOffline = device.SupportsOffline,
                AssignedPersonaId = device.AssignedPersonaId,
                IsApproved = device.IsApproved,
                WebhookUrl = WebhookBaseUrl,
                Created = device.Created,
                LastModified = device.LastModified
            };

            return DeviceResult.Success(device.DeviceId, dto);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating device {DeviceId}",
                typeof(UpdateDeviceCommandHandler), request.DeviceId);
            return DeviceResult.Failure("Error interno del sistema al actualizar el dispositivo");
        }
    }
}
