namespace CleanArchitecture.Application.Features.Dashboard.Dtos;

public class TenantDashboardDto
{
    public TenantMetricsDto Metrics { get; set; } = null!;
    public List<GroupAttendanceDistributionDto> AttendanceDistribution { get; set; } = null!;
    public TopGroupsDto TopGroups { get; set; } = null!;
}

public class TenantMetricsDto
{
    public int TotalActiveGroups { get; set; }
    public int TotalRegisteredPersons { get; set; }
    public int AttendancesToday { get; set; }
}

public class GroupAttendanceDistributionDto
{
    public Guid GroupId { get; set; }
    public string GroupName { get; set; } = null!;
    public List<DailyAttendanceDto> DailyAttendance { get; set; } = null!;
}

public class DailyAttendanceDto
{
    public DateOnly Date { get; set; }
    public int Count { get; set; }
}

public class TopGroupsDto
{
    public List<GroupRankingDto> Best { get; set; } = null!;
    public List<GroupRankingDto> Worst { get; set; } = null!;
}

public class GroupRankingDto
{
    public Guid GroupId { get; set; }
    public string GroupName { get; set; } = null!;
    public decimal AttendanceRate { get; set; }
    public int TotalExpected { get; set; }
    public int TotalPresent { get; set; }
}
