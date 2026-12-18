using System.Security.Cryptography;
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Application.Devices.Commands;

public class CreateDeviceCommand : IRequest<DeviceResult>
{
    public string Name { get; set; } = string.Empty;
    public string PhysicalDeviceId { get; set; } = string.Empty;
    public string DeviceType { get; set; } = "BIOMETRIC_TERMINAL";
    public Guid? GroupId { get; set; }
    public decimal? GeoLat { get; set; }
    public decimal? GeoLng { get; set; }
    public string? Timezone { get; set; }
    public string? ApiKey { get; set; }
    public string? Description { get; set; }
}

public class CreateDeviceCommandHandler : IRequestHandler<CreateDeviceCommand, DeviceResult>
{
    private readonly IApplicationDbContext _context;
    private readonly IUser _currentUserService;
    private readonly IAppLogger _logger;
    private readonly IRolePermissionService _permissionService;

    private const string WebhookBaseUrl = "https://puntualito-backend-a5cqfrd9ahe7c7h8.canadacentral-01.azurewebsites.net/api/webhook/iclock/cdata";

    public CreateDeviceCommandHandler(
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

    public async Task<DeviceResult> Handle(CreateDeviceCommand request, CancellationToken cancellationToken)
    {
        try
        {
            _logger.LogInformation("Creating device", typeof(CreateDeviceCommandHandler));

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

            // 2. Validate permissions: Only ADMIN and SUPER_ADMIN can create devices
            var userRoles = await _permissionService.GetUserActiveRolesAsync(currentUserGuid);
            var canCreate = userRoles.Contains("ADMIN") || userRoles.Contains("SUPER_ADMIN");

            if (!canCreate)
            {
                return DeviceResult.Failure("Solo administradores pueden registrar dispositivos");
            }

            // 3. Determine target tenant
            if (currentPersona.TenantId == null)
            {
                return DeviceResult.Failure("Debe pertenecer a un tenant para registrar dispositivos");
            }

            var targetTenantId = currentPersona.TenantId.Value;

            // 4. Validate required fields
            if (string.IsNullOrWhiteSpace(request.Name))
            {
                return DeviceResult.Failure("El nombre del dispositivo es obligatorio");
            }

            if (string.IsNullOrWhiteSpace(request.PhysicalDeviceId))
            {
                return DeviceResult.Failure("El número de serie (PhysicalDeviceId) es obligatorio");
            }

            // 5. El numero de serie no se puede repetir.
            //
            // La busqueda es GLOBAL, sin filtrar por empresa, porque AK_Devices_PhysicalDeviceId
            // es una clave alternativa unica de toda la tabla. Filtrando por tenant, un serie ya
            // usado en OTRA empresa no aparecia, la validacion pasaba de largo y el SaveChanges
            // reventaba con "Violation of UNIQUE KEY constraint 'AK_Devices_PhysicalDeviceId'":
            // el admin recibia un 500 en vez del mensaje que este mismo bloque le queria dar.
            var existingDevice = await _context.Devices
                .FirstOrDefaultAsync(d => d.PhysicalDeviceId == request.PhysicalDeviceId, cancellationToken);

            if (existingDevice != null)
            {
                // Se distingue el caso propio del ajeno a proposito. Si esta en su empresa, el
                // admin puede ir a buscarlo y resolverlo solo. Si esta en otra, NO se dice de
                // cual: eso le confirmaria a cualquiera que ese aparato existe en el sistema y
                // en manos de quien.
                return DeviceResult.Failure(existingDevice.TenantId == targetTenantId
                    ? $"Ya existe un dispositivo con el número de serie '{request.PhysicalDeviceId}' en esta organización"
                    : $"El número de serie '{request.PhysicalDeviceId}' ya está registrado en el sistema. Si creés que es un error, escribinos.");
            }

            // 6. Validate GroupId if provided
            string? groupName = null;
            if (request.GroupId.HasValue)
            {
                var group = await _context.Groups
                    .FirstOrDefaultAsync(g => g.GroupId == request.GroupId.Value &&
                                             g.TenantId == targetTenantId &&
                                             !g.Archived, cancellationToken);
                if (group == null)
                {
                    return DeviceResult.Failure("El grupo especificado no existe o no pertenece a esta organización");
                }
                groupName = group.Name;
            }

            // 7. Auto-generate ApiKey if not provided
            var apiKey = request.ApiKey;
            if (string.IsNullOrWhiteSpace(apiKey))
            {
                apiKey = GenerateApiKey();
            }

            // 8. Create the device
            var newDevice = new Device
            {
                DeviceId = Guid.NewGuid(),
                TenantId = targetTenantId,
                PhysicalDeviceId = request.PhysicalDeviceId,
                Name = request.Name,
                Description = request.Description,
                DeviceType = request.DeviceType,
                IsActive = true,
                GeoLat = request.GeoLat,
                GeoLng = request.GeoLng,
                ApiKey = apiKey,
                Timezone = request.Timezone,
                GroupId = request.GroupId,
                IsApproved = true,
                RequiresBiometric = true,
                SupportsOffline = false
            };

            _context.Devices.Add(newDevice);
            await _context.SaveChangesAsync(cancellationToken);

            _logger.LogInformation("Device created successfully: {DeviceId}",
                typeof(CreateDeviceCommandHandler), newDevice.DeviceId);

            // 9. Prepare response
            var dto = new DeviceDetailDto
            {
                DeviceId = newDevice.DeviceId,
                TenantId = newDevice.TenantId,
                PhysicalDeviceId = newDevice.PhysicalDeviceId,
                Name = newDevice.Name,
                Description = newDevice.Description,
                DeviceType = newDevice.DeviceType,
                IsActive = newDevice.IsActive,
                GeoLat = newDevice.GeoLat,
                GeoLng = newDevice.GeoLng,
                ApiKey = newDevice.ApiKey,
                Timezone = newDevice.Timezone,
                GroupId = newDevice.GroupId,
                GroupName = groupName,
                LastSyncAt = newDevice.LastSyncAt,
                ClockSkewSeconds = newDevice.ClockSkewSeconds,
                ClockSkewDetected = newDevice.ClockSkewDetected,
                LastSeen = newDevice.LastSeen,
                Platform = newDevice.Platform,
                Model = newDevice.Model,
                RequiresBiometric = newDevice.RequiresBiometric,
                SupportsOffline = newDevice.SupportsOffline,
                AssignedPersonaId = newDevice.AssignedPersonaId,
                IsApproved = newDevice.IsApproved,
                WebhookUrl = WebhookBaseUrl,
                Created = newDevice.Created,
                LastModified = newDevice.LastModified
            };

            return DeviceResult.Success(newDevice.DeviceId, dto);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating device", typeof(CreateDeviceCommandHandler));
            return DeviceResult.Failure("Error interno del sistema al registrar el dispositivo");
        }
    }

    private static string GenerateApiKey()
    {
        var bytes = RandomNumberGenerator.GetBytes(16);
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }
}
