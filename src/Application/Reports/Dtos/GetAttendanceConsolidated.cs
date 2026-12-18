// src/Application/Features/Reports/Queries/GetAttendanceConsolidated/AttendanceConsolidatedDto.cs

namespace CleanArchitecture.Application.Reports.Dtos;

/// <summary>
/// DTO principal del reporte consolidado
/// </summary>
public class AttendanceConsolidatedDto
{
    public ConsolidatedSummaryDto Summary { get; set; } = new();
    public List<GroupAttendanceDto> ByGroup { get; set; } = new();
    public List<DailyConsolidatedDto> ByDate { get; set; } = new();
}

/// <summary>
/// Resumen general del reporte
/// </summary>
public class ConsolidatedSummaryDto
{
    public int TotalGroups { get; set; }
    public int TotalPersons { get; set; }

    /// <summary>
    /// Días programados para trabajar en el período (persona-días)
    /// </summary>
    public int ScheduledDays { get; set; }

    /// <summary>
    /// Días con asistencia registrada (persona-días)
    /// </summary>
    public int AttendedDays { get; set; }

    /// <summary>
    /// Días con marcación completa (entrada Y salida)
    /// </summary>
    public int CompleteDays { get; set; }

    /// <summary>
    /// Tasa de asistencia: ¿Vinieron cuando debían?
    /// AttendedDays / ScheduledDays × 100
    /// </summary>
    public double AttendanceRate { get; set; }

    /// <summary>
    /// Tasa de marcación completa: ¿Marcaron entrada Y salida?
    /// CompleteDays / ScheduledDays × 100
    /// </summary>
    public double CompleteMarkRate { get; set; }

    public DateRangeDto DateRange { get; set; } = new();

    // Mantener por retrocompatibilidad
    [Obsolete("Use AttendanceRate instead")]
    public double AvgAttendanceRate => AttendanceRate;

    [Obsolete("Use AttendedDays instead")]
    public int TotalRegisters => AttendedDays;
}

/// <summary>
/// Rango de fechas del reporte
/// </summary>
public class DateRangeDto
{
    public DateTime From { get; set; }
    public DateTime To { get; set; }
}

/// <summary>
/// Métricas de asistencia por grupo
/// </summary>
public class GroupAttendanceDto
{
    public Guid GroupId { get; set; }
    public string GroupName { get; set; } = string.Empty;
    public string GroupType { get; set; } = string.Empty;
    public int TotalPersons { get; set; }

    /// <summary>
    /// Días programados para trabajar en el período
    /// </summary>
    public int ScheduledDays { get; set; }

    /// <summary>
    /// Días con asistencia registrada
    /// </summary>
    public int AttendedDays { get; set; }

    /// <summary>
    /// Días con marcación completa (entrada Y salida)
    /// </summary>
    public int CompleteDays { get; set; }

    /// <summary>
    /// Tasa de asistencia: AttendedDays / ScheduledDays × 100
    /// </summary>
    public double AttendanceRate { get; set; }

    /// <summary>
    /// Tasa de marcación completa: CompleteDays / ScheduledDays × 100
    /// </summary>
    public double CompleteMarkRate { get; set; }

    // Mantener por retrocompatibilidad
    [Obsolete("Use AttendedDays instead")]
    public int TotalRegisters => AttendedDays;

    [Obsolete("Use ScheduledDays instead")]
    public int DaysWithRegisters => ScheduledDays;

    [Obsolete("Use AttendanceRate instead")]
    public double AvgAttendanceRate => AttendanceRate;
}

/// <summary>
/// Evolución diaria consolidada
/// </summary>
public class DailyConsolidatedDto
{
    public DateTime Date { get; set; }

    /// <summary>
    /// Personas que debían trabajar este día
    /// </summary>
    public int ScheduledPersons { get; set; }

    /// <summary>
    /// Personas que asistieron
    /// </summary>
    public int AttendedPersons { get; set; }

    /// <summary>
    /// Personas con marcación completa (entrada Y salida)
    /// </summary>
    public int CompleteMarkPersons { get; set; }

    /// <summary>
    /// Tasa de asistencia del día
    /// </summary>
    public double AttendanceRate { get; set; }

    // Mantener por retrocompatibilidad
    [Obsolete("Use AttendedPersons instead")]
    public int TotalRegisters => AttendedPersons;
}
