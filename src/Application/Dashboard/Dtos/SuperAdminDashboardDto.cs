// Application/Features/Dashboard/Dtos/SuperAdminDashboardDto.cs
namespace CleanArchitecture.Application.Features.Dashboard.Dtos;

public class SuperAdminDashboardDto
{
    public PlatformHealthDto PlatformHealth { get; set; } = null!;
    public ActivityMetricsDto ActivityMetrics { get; set; } = null!;
}

public class PlatformHealthDto
{
    public int TotalTenants { get; set; }
    public int ActiveTenants { get; set; }
    public int InactiveTenants { get; set; }
    public int TodayAttendances { get; set; }
}

public class ActivityMetricsDto
{
    public int Last7DaysAttendances { get; set; }
    public int Last30DaysAttendances { get; set; }
    public List<AttendanceTrendDto> AttendancesTrend { get; set; } = new();
    public List<TenantActivityDto> TopTenantsByActivity { get; set; } = new();
}

public class AttendanceTrendDto
{
    public DateOnly Date { get; set; }
    public int Count { get; set; }
}

public class TenantActivityDto
{
    public Guid TenantId { get; set; }
    public string TenantName { get; set; } = string.Empty;
    public int AttendanceCount { get; set; }
}
