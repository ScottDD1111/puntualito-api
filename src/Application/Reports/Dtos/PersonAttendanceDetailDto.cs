namespace CleanArchitecture.Application.Reports.Dtos;

/// <summary>
/// DTO principal de respuesta con toda la información de asistencias de una persona
/// </summary>
public class PersonAttendanceDetailDto
{
    public PersonInfoDto Person { get; set; } = new();
    public AttendanceSummaryDto Summary { get; set; } = new();
    public List<DailyAttendanceDetailDto> DailyDetail { get; set; } = new();
}

/// <summary>
/// Información básica de la persona
/// </summary>
public class PersonInfoDto
{
    public Guid Id { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string DocumentNumber { get; set; } = string.Empty;
    public List<GroupInfoDto> Groups { get; set; } = new();
}

/// <summary>
/// Información básica de un grupo
/// </summary>
public class GroupInfoDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
}

/// <summary>
/// Resumen de asistencias del período consultado
/// </summary>
public class AttendanceSummaryDto
{
    public int TotalDays { get; set; }
    public int DaysWithRegister { get; set; }
    public int DaysWithoutRegister { get; set; }
    public double AttendanceRate { get; set; }
}

/// <summary>
/// Detalle de asistencia para un día específico
/// </summary>
public class DailyAttendanceDetailDto
{
    public DateTime Date { get; set; }
    public bool HasRegister { get; set; }

    // Siguientes campos solo aplican cuando HasRegister = true
    public string? RegisterTime { get; set; }
    public string? Method { get; set; }
    public string? SupervisorName { get; set; }
    public Guid? EvidenceFileId { get; set; }
    public LocationDto? Location { get; set; }
}

/// <summary>
/// Coordenadas de geolocalización
/// </summary>
public class LocationDto
{
    public double Lat { get; set; }
    public double Lng { get; set; }
}
