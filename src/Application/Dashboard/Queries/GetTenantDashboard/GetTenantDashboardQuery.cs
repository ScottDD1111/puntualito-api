using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Features.Dashboard.Dtos;
using CleanArchitecture.Application.Common.Exceptions;

namespace CleanArchitecture.Application.Features.Dashboard.Queries.GetTenantDashboard;

public record GetTenantDashboardQuery : IRequest<TenantDashboardDto>
{
}

public class GetTenantDashboardQueryHandler
    : IRequestHandler<GetTenantDashboardQuery, TenantDashboardDto>
{
    private readonly IApplicationDbContext _context;
    private readonly IUser _currentUser;
    private readonly ITenantContextService _tenantContext;

    public GetTenantDashboardQueryHandler(
        IApplicationDbContext context,
        IUser currentUser,
        ITenantContextService tenantContext)
    {
        _context = context;
        _currentUser = currentUser;
        _tenantContext = tenantContext;
    }

    public async Task<TenantDashboardDto> Handle(
        GetTenantDashboardQuery request,
        CancellationToken cancellationToken)
    {
        // Validar permisos y obtener tenantId
        var tenantId = await ValidateAndGetTenantIdAsync(cancellationToken);

        var now = DateTime.UtcNow;
        var today = DateOnly.FromDateTime(now);
        var last7Days = today.AddDays(-6);  // 6 días atrás + hoy = 7 días

        // Ejecutar queries
        var metrics = await GetMetricsAsync(tenantId, today, cancellationToken);
        var distribution = await GetAttendanceDistributionAsync(tenantId, last7Days, today, cancellationToken);
        var topGroups = await GetTopGroupsAsync(tenantId, last7Days, today, cancellationToken);

        return new TenantDashboardDto
        {
            Metrics = metrics,
            AttendanceDistribution = distribution,
            TopGroups = topGroups
        };
    }

    private async Task<Guid> ValidateAndGetTenantIdAsync(CancellationToken cancellationToken)
    {
        // Obtener TenantId del contexto
        var tenantId = _tenantContext.GetTenantId();
        if (!tenantId.HasValue)
        {
            throw new UnauthorizedAccessException("No se pudo determinar el tenant del usuario");
        }

        // Validar que el usuario tiene rol ADMIN
        var currentUserId = _currentUser.PersonaId;
        if (string.IsNullOrEmpty(currentUserId) || !Guid.TryParse(currentUserId, out var userGuid))
        {
            throw new UnauthorizedAccessException("Usuario no autenticado");
        }

        var hasAdminRole = await _context.PersonaRoles
            .Where(ur => ur.PersonaId == userGuid
                && ur.IsActive
                && (ur.ExpiresAt == null || ur.ExpiresAt > DateTimeOffset.UtcNow))
            .AnyAsync(ur => ur.Role!.RoleKey == "ADMIN", cancellationToken);

        if (!hasAdminRole)
        {
            throw new ForbiddenAccessException("Solo usuarios ADMIN pueden acceder al dashboard");
        }

        return tenantId.Value;
    }

    private async Task<TenantMetricsDto> GetMetricsAsync(
        Guid tenantId,
        DateOnly today,
        CancellationToken cancellationToken)
    {
        var todayStart = today.ToDateTime(TimeOnly.MinValue);
        var todayEnd = today.ToDateTime(TimeOnly.MaxValue);

        // Total de grupos activos
        var totalActiveGroups = await _context.Groups
            .Where(g => g.TenantId == tenantId && g.IsActive)
            .CountAsync(cancellationToken);

        // Total de personas registradas (activas)
        var totalRegisteredPersons = await _context.Personas
            .Where(p => p.TenantId == tenantId && p.IsActive)
            .CountAsync(cancellationToken);

        // Asistencias hoy
        var attendancesToday = await _context.Attendances
            .Where(a => a.TenantId == tenantId
                && a.Timestamp >= todayStart
                && a.Timestamp <= todayEnd)
            .CountAsync(cancellationToken);

        return new TenantMetricsDto
        {
            TotalActiveGroups = totalActiveGroups,
            TotalRegisteredPersons = totalRegisteredPersons,
            AttendancesToday = attendancesToday
        };
    }

    private async Task<List<GroupAttendanceDistributionDto>> GetAttendanceDistributionAsync(
        Guid tenantId,
        DateOnly startDate,
        DateOnly endDate,
        CancellationToken cancellationToken)
    {
        var startDateTime = startDate.ToDateTime(TimeOnly.MinValue);
        var endDateTime = endDate.ToDateTime(TimeOnly.MaxValue);

        // Obtener asistencias agrupadas por grupo y fecha
        var attendanceData = await _context.Attendances
            .Where(a => a.TenantId == tenantId
                && a.Timestamp >= startDateTime
                && a.Timestamp <= endDateTime)
            .GroupBy(a => new { a.GroupId, Date = DateOnly.FromDateTime(a.Timestamp) })
            .Select(g => new
            {
                g.Key.GroupId,
                g.Key.Date,
                Count = g.Count()
            })
            .ToListAsync(cancellationToken);

        // Obtener nombres de grupos
        var groupIds = attendanceData.Select(a => a.GroupId).Distinct().ToList();
        var groups = await _context.Groups
            .Where(g => groupIds.Contains(g.GroupId))
            .Select(g => new { g.GroupId, g.Name })
            .ToListAsync(cancellationToken);

        // Generar todos los días del rango
        var allDates = Enumerable.Range(0, 7)
            .Select(i => startDate.AddDays(i))
            .ToList();

        // Construir resultado
        var result = groups.Select(group =>
        {
            var groupAttendances = attendanceData
                .Where(a => a.GroupId == group.GroupId)
                .ToList();

            var dailyAttendance = allDates.Select(date =>
            {
                var dayData = groupAttendances.FirstOrDefault(a => a.Date == date);
                return new DailyAttendanceDto
                {
                    Date = date,
                    Count = dayData?.Count ?? 0
                };
            }).ToList();

            return new GroupAttendanceDistributionDto
            {
                GroupId = group.GroupId,
                GroupName = group.Name,
                DailyAttendance = dailyAttendance
            };
        }).ToList();

        return result;
    }

    private async Task<TopGroupsDto> GetTopGroupsAsync(
        Guid tenantId,
        DateOnly startDate,
        DateOnly endDate,
        CancellationToken cancellationToken)
    {
        var startDateTime = startDate.ToDateTime(TimeOnly.MinValue);
        var endDateTime = endDate.ToDateTime(TimeOnly.MaxValue);

        // Contar asistencias por grupo en los últimos 7 días
        var groupAttendances = await _context.Attendances
            .Where(a => a.TenantId == tenantId
                && a.Timestamp >= startDateTime
                && a.Timestamp <= endDateTime)
            .GroupBy(a => a.GroupId)
            .Select(g => new
            {
                GroupId = g.Key,
                TotalPresent = g.Count()
            })
            .ToListAsync(cancellationToken);

        // Obtener información de grupos
        var groupIds = groupAttendances.Select(a => a.GroupId).ToList();
        var groups = await _context.Groups
            .Where(g => groupIds.Contains(g.GroupId))
            .Select(g => new { g.GroupId, g.Name })
            .ToListAsync(cancellationToken);

        // Construir rankings (simplificado: ordenar por total de asistencias)
        var rankings = groupAttendances
            .Select(ga => new GroupRankingDto
            {
                GroupId = ga.GroupId,
                GroupName = groups.FirstOrDefault(g => g.GroupId == ga.GroupId)?.Name ?? "Desconocido",
                TotalPresent = ga.TotalPresent,
                TotalExpected = 0, // Simplificado: no calculamos esperadas
                AttendanceRate = 0 // Simplificado: no calculamos tasa
            })
            .OrderByDescending(g => g.TotalPresent)
            .ToList();

        return new TopGroupsDto
        {
            Best = rankings.Take(5).ToList(),
            Worst = rankings.OrderBy(g => g.TotalPresent).Take(5).ToList()
        };
    }
}

