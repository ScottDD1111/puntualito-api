using CleanArchitecture.Application.Common.Interfaces;

namespace CleanArchitecture.Application.Features.Dashboard.Dtos;

public class DirectorDashboardDto
{
    public DirectorMetricsDto Metrics { get; set; } = null!;
    public List<RecentAttendanceDto> RecentAttendances { get; set; } = null!; // Últimas 10 asistencias
    public DirectorGroupInfoDto GroupInfo { get; set; } = null!; // Info de SU grupo
}

public class DirectorMetricsDto
{
    public int TotalPersonsInGroup { get; set; }        // Personas en MI grupo
    public int AttendancesToday { get; set; }           // Asistencias HOY en MI grupo
    public int AttendancesThisMonth { get; set; }       // Asistencias ESTE MES en MI grupo
}

public class RecentAttendanceDto
{
    public Guid AttendanceId { get; set; }
    public string PersonName { get; set; } = null!;    // Nombre completo de la persona
    public DateTime Timestamp { get; set; }            // Fecha y hora del registro
    public string Type { get; set; } = null!;          // "CHECK_IN" o "CHECK_OUT"
    public string Method { get; set; } = null!;        // "SELF_SERVICE", "SUPERVISOR_ASSISTED", etc.
}

public class DirectorGroupInfoDto
{
    public Guid GroupId { get; set; }
    public string GroupName { get; set; } = null!;
    public string GroupType { get; set; } = null!;
    public string? LeaderName { get; set; }
    public bool IsActive { get; set; }
}
