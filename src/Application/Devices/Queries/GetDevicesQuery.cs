using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Common.Models;
using MediatR;
using Microsoft.EntityFrameworkCore;
using CleanArchitecture.Application.Common.Security;

namespace CleanArchitecture.Application.Devices.Queries;

// Hermano de GetDeviceByIdQuery, mismo agujero: se monta con RequireAuthorization() +
// RequireFeature(BiometricDevices) y nada mas. Los tres commands de la carpeta ya exigian
// ADMIN; las dos lecturas habian quedado afuera.
[Authorize(Roles = "ADMIN,SUPER_ADMIN")]
public class GetDevicesQuery : IRequest<PaginatedList<DeviceListDto>>
{
    public int PageNumber { get; set; } = 1;
    public int PageSize { get; set; } = 10;
    public string? DeviceType { get; set; }
    public bool? IsActive { get; set; }
    public Guid? GroupId { get; set; }
    public string? SearchTerm { get; set; }
}

public class GetDevicesQueryHandler : IRequestHandler<GetDevicesQuery, PaginatedList<DeviceListDto>>
{
    private readonly IApplicationDbContext _context;
    private readonly IUser _currentUserService;
    private readonly IAppLogger _logger;

    public GetDevicesQueryHandler(
        IApplicationDbContext context,
        IUser currentUserService,
        IAppLogger logger)
    {
        _context = context;
        _currentUserService = currentUserService;
        _logger = logger;
    }

    public async Task<PaginatedList<DeviceListDto>> Handle(GetDevicesQuery request, CancellationToken cancellationToken)
    {
        _logger.LogInformation("Getting devices page {PageNumber}", typeof(GetDevicesQueryHandler), request.PageNumber);

        // Get current user's tenant
        var currentUserId = _currentUserService.PersonaId;
        if (string.IsNullOrEmpty(currentUserId) || !Guid.TryParse(currentUserId, out var currentUserGuid))
        {
            return new PaginatedList<DeviceListDto>(new List<DeviceListDto>(), 0, request.PageNumber, request.PageSize);
        }

        var currentPersona = await _context.Personas
            .FirstOrDefaultAsync(p => p.PersonaId == currentUserGuid, cancellationToken);

        if (currentPersona == null)
        {
            return new PaginatedList<DeviceListDto>(new List<DeviceListDto>(), 0, request.PageNumber, request.PageSize);
        }

        // Build query
        var query = _context.Devices.AsQueryable();

        // Filter by tenant (unless SUPER_ADMIN)
        if (currentPersona.TenantId != null)
        {
            query = query.Where(d => d.TenantId == currentPersona.TenantId);
        }

        // Filter by DeviceType — default: exclude personal mobile devices
        if (!string.IsNullOrWhiteSpace(request.DeviceType))
        {
            query = query.Where(d => d.DeviceType == request.DeviceType);
        }
        else
        {
            query = query.Where(d => d.DeviceType != "MOBILE" && d.DeviceType != "TABLET");
        }

        // Filter by active status
        if (request.IsActive.HasValue)
        {
            query = query.Where(d => d.IsActive == request.IsActive.Value);
        }

        // Filter by GroupId
        if (request.GroupId.HasValue)
        {
            query = query.Where(d => d.GroupId == request.GroupId.Value);
        }

        // Search by name or PhysicalDeviceId
        if (!string.IsNullOrWhiteSpace(request.SearchTerm))
        {
            var term = request.SearchTerm.ToLower();
            query = query.Where(d => d.Name.ToLower().Contains(term) ||
                                     d.PhysicalDeviceId.ToLower().Contains(term));
        }

        // Order by name
        query = query.OrderBy(d => d.Name);

        // Get total count
        var totalCount = await query.CountAsync(cancellationToken);

        // Get page with group name via join
        var items = await query
            .GroupJoin(
                _context.Groups,
                d => d.GroupId,
                g => g.GroupId,
                (d, groups) => new { Device = d, Groups = groups })
            .SelectMany(
                x => x.Groups.DefaultIfEmpty(),
                (x, g) => new DeviceListDto
                {
                    DeviceId = x.Device.DeviceId,
                    Name = x.Device.Name,
                    PhysicalDeviceId = x.Device.PhysicalDeviceId,
                    DeviceType = x.Device.DeviceType,
                    GroupId = x.Device.GroupId,
                    GroupName = g != null ? g.Name : null,
                    IsActive = x.Device.IsActive,
                    LastSeen = x.Device.LastSeen,
                    LastSyncAt = x.Device.LastSyncAt,
                    ClockSkewDetected = x.Device.ClockSkewDetected,
                    Timezone = x.Device.Timezone
                })
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(cancellationToken);

        return new PaginatedList<DeviceListDto>(items, totalCount, request.PageNumber, request.PageSize);
    }
}
