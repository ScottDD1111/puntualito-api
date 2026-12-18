namespace CleanArchitecture.Application.Personas.Dtos;

/// <summary>
/// DTO para enviar los turnos asignados a una persona en el login
/// </summary>
public class MyScheduleAssignmentDto
{
    /// <summary>
    /// Día de la semana: 0=Domingo, 1=Lunes...6=Sábado
    /// </summary>
    public int DayOfWeek { get; set; }

    /// <summary>
    /// Nombre del turno (ej: "Turno Mañana")
    /// </summary>
    public string ShiftName { get; set; } = string.Empty;

    /// <summary>
    /// Código corto del turno (ej: "TM")
    /// </summary>
    public string ShiftCode { get; set; } = string.Empty;

    /// <summary>
    /// Hora de inicio del turno
    /// </summary>
    public TimeSpan StartTime { get; set; }

    /// <summary>
    /// Hora de fin del turno
    /// </summary>
    public TimeSpan EndTime { get; set; }

    /// <summary>
    /// Color para mostrar en UI (ej: "#4CAF50")
    /// </summary>
    public string Color { get; set; } = "#4CAF50";

    /// <summary>
    /// True si la asignación viene del grupo, false si es individual
    /// </summary>
    public bool IsGroupLevel { get; set; }

    /// <summary>
    /// ID de la plantilla de turno para referencia
    /// </summary>
    public Guid? ShiftTemplateId { get; set; }

    /// <summary>
    /// Minutos de descanso/almuerzo del turno
    /// </summary>
    public int BreakMinutes { get; set; } = 0;
}
