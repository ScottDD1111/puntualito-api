using CleanArchitecture.Domain.Common;

namespace CleanArchitecture.Domain.Entities;

public class ShiftTemplate : BaseAuditableEntity
{
    public Guid ShiftTemplateId { get; set; }
    public Guid TenantId { get; set; }
    public required string Name { get; set; }
    public required string Code { get; set; }
    public TimeOnly StartTime { get; set; }
    public TimeOnly EndTime { get; set; }
    // Tolerancia de entrada: ventana simétrica alrededor del inicio del turno
    public int EntryToleranceMinutes { get; set; } = 15;
    // Tolerancia de salida: ventana simétrica alrededor del fin del turno
    public int ExitToleranceMinutes { get; set; } = 15;
    public int BreakMinutes { get; set; } = 0;
    public bool IsFlexible { get; set; } = false;
    public decimal? MinHoursRequired { get; set; }
    public decimal RateMultiplier { get; set; } = 1.0m;
    public bool IsActive { get; set; } = true;
    public string? Color { get; set; }
    public string? Description { get; set; }

    // Navigation Properties
    public virtual Tenant Tenant { get; set; } = null!;

    // Collection Navigation Properties
    public virtual ICollection<ScheduleAssignment> Assignments { get; set; } = new List<ScheduleAssignment>();
}
