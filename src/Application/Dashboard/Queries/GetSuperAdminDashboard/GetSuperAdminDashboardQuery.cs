// Application/Features/Dashboard/Queries/GetSuperAdminDashboard/GetSuperAdminDashboardQuery.cs
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Features.Dashboard.Dtos;
using CleanArchitecture.Application.Common.Exceptions;

namespace CleanArchitecture.Application.Features.Dashboard.Queries.GetSuperAdminDashboard;

public record GetSuperAdminDashboardQuery : IRequest<SuperAdminDashboardDto>
{
}

public class GetSuperAdminDashboardQueryHandler
    : IRequestHandler<GetSuperAdminDashboardQuery, SuperAdminDashboardDto>
{
    private readonly IApplicationDbContext _context;
    private readonly IUser _currentUser;
    private readonly IRolePermissionService _permissionService;

    public GetSuperAdminDashboardQueryHandler(
        IApplicationDbContext context,
        IUser currentUser,
        IRolePermissionService permissionService)
    {
        _context = context;
        _currentUser = currentUser;
        _permissionService = permissionService;
    }

    public async Task<SuperAdminDashboardDto> Handle(
     GetSuperAdminDashboardQuery request,
     CancellationToken cancellationToken)
    {
        // Validar que el usuario es SUPER_ADMIN
        await ValidatePermissionsAsync(cancellationToken);

        var now = DateTime.UtcNow;
        var today = DateOnly.FromDateTime(now);
        var last7Days = today.AddDays(-6);  // 6 días atrás + hoy = 7 días
        var last30Days = today.AddDays(-29); // 29 días atrás + hoy = 30 días

        // Ejecutar queries SECUENCIALMENTE
        var platformHealth = await GetPlatformHealthAsync(today, cancellationToken);
        var activityMetrics = await GetActivityMetricsAsync(today, last7Days, last30Days, cancellationToken);

        return new SuperAdminDashboardDto
        {
            PlatformHealth = platformHealth,
            ActivityMetrics = activityMetrics
        };
    }
    private async Task ValidatePermissionsAsync(CancellationToken cancellationToken)
    {
        var currentUserId = _currentUser.PersonaId;
        if (string.IsNullOrEmpty(currentUserId) || !Guid.TryParse(currentUserId, out var userGuid))
        {
            throw new UnauthorizedAccessException("Usuario no autenticado");
        }

        var user = await _context.Personas
            .Include(u => u.PersonaRoles!)
            .ThenInclude(ur => ur.Role)
            .FirstOrDefaultAsync(u => u.PersonaId == userGuid, cancellationToken);

        if (user == null)
        {
            throw new UnauthorizedAccessException("Usuario no encontrado");
        }

        var isSuperAdmin = user.PersonaRoles != null && user.PersonaRoles
            .Any(ur => ur.IsActive &&
                      !ur.IsExpired() &&
                      ur.Role != null &&
                      ur.Role.RoleKey == "SUPER_ADMIN");

        if (!isSuperAdmin)
        {
            throw new ForbiddenAccessException("Solo SUPER_ADMIN puede acceder al dashboard");
        }
    }

    private async Task<PlatformHealthDto> GetPlatformHealthAsync(
        DateOnly today,
        CancellationToken cancellationToken)
    {
        // Contar tenants activos e inactivos
        var tenantStats = await _context.Tenants
            .GroupBy(t => t.IsActive)
            .Select(g => new { IsActive = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);

        var activeTenants = tenantStats.FirstOrDefault(x => x.IsActive)?.Count ?? 0;
        var inactiveTenants = tenantStats.FirstOrDefault(x => !x.IsActive)?.Count ?? 0;

        // Contar asistencias de hoy
        var todayStart = today.ToDateTime(TimeOnly.MinValue);
        var todayEnd = today.ToDateTime(TimeOnly.MaxValue);

        var todayAttendances = await _context.Attendances
            .Where(a => a.Timestamp >= todayStart && a.Timestamp <= todayEnd)
            .CountAsync(cancellationToken);

        return new PlatformHealthDto
        {
            TotalTenants = activeTenants + inactiveTenants,
            ActiveTenants = activeTenants,
            InactiveTenants = inactiveTenants,
            TodayAttendances = todayAttendances
        };
    }

    private async Task<ActivityMetricsDto> GetActivityMetricsAsync(
        DateOnly today,
        DateOnly last7Days,
        DateOnly last30Days,
        CancellationToken cancellationToken)
    {
        var last7DaysStart = last7Days.ToDateTime(TimeOnly.MinValue);
        var last30DaysStart = last30Days.ToDateTime(TimeOnly.MinValue);
        var todayEnd = today.ToDateTime(TimeOnly.MaxValue);

        // Contar asistencias de los últimos 7 y 30 días
        var attendancesByPeriod = await _context.Attendances
            .Where(a => a.Timestamp >= last30DaysStart && a.Timestamp <= todayEnd)
            .GroupBy(a => a.Timestamp >= last7DaysStart)
            .Select(g => new { IsLast7Days = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);

        var last7DaysCount = attendancesByPeriod.FirstOrDefault(x => x.IsLast7Days)?.Count ?? 0;
        var last30DaysCount = attendancesByPeriod.Sum(x => x.Count);

        // Tendencia de asistencias (últimos 7 días)
        var trendData = await _context.Attendances
            .Where(a => a.Timestamp >= last7DaysStart && a.Timestamp <= todayEnd)
            .GroupBy(a => DateOnly.FromDateTime(a.Timestamp))
            .Select(g => new AttendanceTrendDto
            {
                Date = g.Key,
                Count = g.Count()
            })
            .OrderBy(x => x.Date)
            .ToListAsync(cancellationToken);

        // Rellenar días sin datos con 0
        var allDates = Enumerable.Range(0, 7)
            .Select(i => last7Days.AddDays(i))
            .ToList();

        var completeTrend = allDates.Select(date =>
            trendData.FirstOrDefault(t => t.Date == date) ?? new AttendanceTrendDto
            {
                Date = date,
                Count = 0
            })
            .ToList();

        // Top 10 tenants por actividad (últimos 30 días)
        // Top 10 tenants por actividad (últimos 30 días)
        var attendancesByTenant = await _context.Attendances
            .Where(a => a.Timestamp >= last30DaysStart && a.Timestamp <= todayEnd)
            .GroupBy(a => a.TenantId)
            .Select(g => new { TenantId = g.Key, Count = g.Count() })
            .OrderByDescending(x => x.Count)
            .Take(10)
            .ToListAsync(cancellationToken);

        var tenantIds = attendancesByTenant.Select(x => x.TenantId).ToList();

        var tenantNames = await _context.Tenants
            .Where(t => tenantIds.Contains(t.TenantId))
            .Select(t => new { t.TenantId, t.Name })
            .ToListAsync(cancellationToken);

        var topTenants = attendancesByTenant
            .Select(a => new TenantActivityDto
            {
                TenantId = a.TenantId,
                TenantName = tenantNames.FirstOrDefault(t => t.TenantId == a.TenantId)?.Name ?? "Unknown",
                AttendanceCount = a.Count
            })
            .ToList();

        return new ActivityMetricsDto
        {
            Last7DaysAttendances = last7DaysCount,
            Last30DaysAttendances = last30DaysCount,
            AttendancesTrend = completeTrend,
            TopTenantsByActivity = topTenants
        };
    }
}

