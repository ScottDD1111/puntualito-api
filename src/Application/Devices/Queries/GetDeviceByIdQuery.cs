using CleanArchitecture.Application.Common.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;
using CleanArchitecture.Application.Common.Security;

namespace CleanArchitecture.Application.Devices.Queries;

// Devuelve la ApiKey del reloj, que es TODA la autenticacion de los webhooks anonimos: con
// ella se fabrican entradas y salidas de la nomina entera. Create, Update y Delete ya
// exigian ADMIN; la lectura habia quedado afuera del criterio.
[Authorize(Roles = "ADMIN,SUPER_ADMIN")]
public class GetDeviceByIdQuery : IRequest<DeviceDetailDto?>
{
    public Guid DeviceId { get; set; }
}

public class GetDeviceByIdQueryHandler : IRequestHandler<GetDeviceByIdQuery, DeviceDetailDto?>
{
    private readonly IApplicationDbContext _context;
    private readonly IUser _currentUserService;
    private readonly IAppLogger _logger;

    private const string WebhookBaseUrl = "https://puntualito-backend-a5cqfrd9ahe7c7h8.canadacentral-01.azurewebsites.net/api/webhook/iclock/cdata";

    public GetDeviceByIdQueryHandler(
        IApplicationDbContext context,
        IUser currentUserService,
        IAppLogger logger)
    {
        _context = context;
        _currentUserService = currentUserService;
        _logger = logger;
    }

    public async Task<DeviceDetailDto?> Handle(GetDeviceByIdQuery request, CancellationToken cancellationToken)
    {
        _logger.LogInformation("Getting device by ID {DeviceId}", typeof(GetDeviceByIdQueryHandler), request.DeviceId);

        // Get current user's tenant
        var currentUserId = _currentUserService.PersonaId;
        if (string.IsNullOrEmpty(currentUserId) || !Guid.TryParse(currentUserId, out var currentUserGuid))
        {
            return null;
        }

        var currentPersona = await _context.Personas
            .FirstOrDefaultAsync(p => p.PersonaId == currentUserGuid, cancellationToken);

        if (currentPersona == null)
        {
            return null;
        }

        // Build query
        var query = _context.Devices
            .Where(d => d.DeviceId == request.DeviceId)
            .AsQueryable();

        // Filter by tenant (unless SUPER_ADMIN)
        if (currentPersona.TenantId != null)
        {
            query = query.Where(d => d.TenantId == currentPersona.TenantId);
        }

        // Get device with group name via join
        var device = await query
            .GroupJoin(
                _context.Groups,
                d => d.GroupId,
                g => g.GroupId,
                (d, groups) => new { Device = d, Groups = groups })
            .SelectMany(
                x => x.Groups.DefaultIfEmpty(),
                (x, g) => new DeviceDetailDto
                {
                    DeviceId = x.Device.DeviceId,
                    TenantId = x.Device.TenantId,
                    PhysicalDeviceId = x.Device.PhysicalDeviceId,
                    Name = x.Device.Name,
                    Description = x.Device.Description,
                    DeviceType = x.Device.DeviceType,
                    IsActive = x.Device.IsActive,
                    GeoLat = x.Device.GeoLat,
                    GeoLng = x.Device.GeoLng,
                    ApiKey = x.Device.ApiKey,
                    Timezone = x.Device.Timezone,
                    GroupId = x.Device.GroupId,
                    GroupName = g != null ? g.Name : null,
                    LastSyncAt = x.Device.LastSyncAt,
                    ClockSkewSeconds = x.Device.ClockSkewSeconds,
                    ClockSkewDetected = x.Device.ClockSkewDetected,
                    LastSeen = x.Device.LastSeen,
                    Platform = x.Device.Platform,
                    Model = x.Device.Model,
                    RequiresBiometric = x.Device.RequiresBiometric,
                    SupportsOffline = x.Device.SupportsOffline,
                    AssignedPersonaId = x.Device.AssignedPersonaId,
                    IsApproved = x.Device.IsApproved,
                    WebhookUrl = WebhookBaseUrl,
                    Created = x.Device.Created,
                    LastModified = x.Device.LastModified
                })
            .FirstOrDefaultAsync(cancellationToken);

        return device;
    }
}
