namespace CleanArchitecture.Application.Reports.Dtos.GroupDetailsDto;

/// <summary>
/// DTO principal del reporte detallado de grupo - SIMPLIFICADO
/// </summary>
public class GroupDetailDto
{
    public GroupInfoDto Group { get; set; } = default!;
    public GroupMetricsDto Metrics { get; set; } = default!;

    /// <summary>
    /// Matriz de asistencia: cada persona con su estado diario
    /// Esta es la vista principal y única necesaria
    /// </summary>
    public List<PersonAttendanceMatrixDto> AttendanceMatrix { get; set; } = new();

    /// <summary>
    /// Registros raw - solo se incluye si se solicita explícitamente
    /// </summary>
    public List<AttendanceRecordDto>? RawAttendances { get; set; }
}

/// <summary>
/// Información básica del grupo
/// </summary>
public class GroupInfoDto
{
    public Guid GroupId { get; set; }
    public string GroupName { get; set; } = string.Empty;
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public int TotalDays { get; set; }
    public int TotalPersons { get; set; }
}

/// <summary>
/// Métricas generales del grupo - SIMPLIFICADO
/// </summary>
public class GroupMetricsDto
{
    /// <summary>
    /// Persona-días programados (según schedule)
    /// </summary>
    public int ScheduledDays { get; set; }

    /// <summary>
    /// Persona-días con asistencia
    /// </summary>
    public int AttendedDays { get; set; }

    /// <summary>
    /// Personas que asistieron al menos una vez
    /// </summary>
    public int PersonsWhoAttended { get; set; }

    /// <summary>
    /// % de asistencia: AttendedDays / ScheduledDays * 100
    /// </summary>
    public decimal AttendanceRate { get; set; }

    // Retrocompatibilidad
    [Obsolete("Use ScheduledDays")]
    public int TotalDaysAnalyzed => ScheduledDays;

    [Obsolete("Use AttendedDays")]
    public int TotalRegisters => AttendedDays;

    [Obsolete("Use AttendanceRate")]
    public decimal AverageAttendanceRate => AttendanceRate;
}

/// <summary>
/// Matriz de asistencia por persona - NUEVA ESTRUCTURA UNIFICADA
/// Reemplaza PersonsSummary + WeeklyHeatMap
/// </summary>
public class PersonAttendanceMatrixDto
{
    public Guid PersonId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string DocumentNumber { get; set; } = string.Empty;

    /// <summary>
    /// Días programados para esta persona
    /// </summary>
    public int ScheduledDays { get; set; }

    /// <summary>
    /// Días con asistencia
    /// </summary>
    public int AttendedDays { get; set; }

    /// <summary>
    /// % de asistencia individual
    /// </summary>
    public decimal AttendanceRate { get; set; }

    /// <summary>
    /// Estado de cada día: fecha -> estado
    /// </summary>
    public List<DayStatusDto> DailyStatus { get; set; } = new();
}

/// <summary>
/// Estado de asistencia de un día específico
/// </summary>
public class DayStatusDto
{
    public DateOnly Date { get; set; }

    /// <summary>
    /// Si estaba programado para trabajar este día
    /// </summary>
    public bool IsScheduled { get; set; }

    /// <summary>
    /// Si tiene check-in
    /// </summary>
    public bool HasCheckIn { get; set; }

    /// <summary>
    /// Si tiene check-out
    /// </summary>
    public bool HasCheckOut { get; set; }

    /// <summary>
    /// Hora de entrada (si tiene)
    /// </summary>
    public TimeOnly? CheckInTime { get; set; }

    /// <summary>
    /// Hora de salida (si tiene)
    /// </summary>
    public TimeOnly? CheckOutTime { get; set; }

    /// <summary>
    /// Estado resumido: "complete" (E+S), "partial" (solo E o S), "absent" (nada), "not-scheduled" (no debía trabajar)
    /// </summary>
    public string Status { get; set; } = string.Empty;
}

/// <summary>
/// Registro individual de asistencia (solo si se solicita)
/// </summary>
public class AttendanceRecordDto
{
    public Guid AttendanceId { get; set; }
    public DateOnly Date { get; set; }
    public TimeOnly Time { get; set; }
    public Guid PersonId { get; set; }
    public string PersonFullName { get; set; } = string.Empty;
    public string Method { get; set; } = string.Empty;
    public string AttendanceType { get; set; } = string.Empty;
}

// ============ DEPRECADOS - mantener por retrocompatibilidad ============

[Obsolete("Use AttendanceMatrix instead")]
public class PersonSummaryDto
{
    public Guid PersonId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string DocumentNumber { get; set; } = string.Empty;
    public int TotalRegisters { get; set; }
    public decimal AttendanceRate { get; set; }
}

[Obsolete("Use AttendanceMatrix.DailyStatus instead")]
public class WeeklyHeatMapDto
{
    public int WeekNumber { get; set; }
    public string WeekLabel { get; set; } = string.Empty;
    public Dictionary<string, DayHeatDto> Days { get; set; } = new();
}

[Obsolete("Use DayStatusDto instead")]
public class DayHeatDto
{
    public decimal AttendanceRate { get; set; }
    public int RegisterCount { get; set; }
    public string Status { get; set; } = string.Empty;
}

[Obsolete("Removed - not useful")]
public class HourlyDistributionDto
{
    public int Hour { get; set; }
    public int Count { get; set; }
    public decimal Percentage { get; set; }
}
