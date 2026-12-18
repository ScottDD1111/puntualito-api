// src/Domain/Entities/WorkSchedule.cs
using CleanArchitecture.Domain.Common;
using CleanArchitecture.Domain.Enums;

namespace CleanArchitecture.Domain.Entities;

public class WorkSchedule : BaseAuditableEntity
{
    public Guid ScheduleId { get; set; }
    public Guid PersonaId { get; set; }
    public Guid TenantId { get; set; }
    public WorkDayOfWeek DayOfWeek { get; set; }
    public TimeOnly StartTime { get; set; }
    public TimeOnly EndTime { get; set; }
    public bool IsActive { get; set; } = true;
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }

    // Navigation properties
    public virtual Persona Persona { get; set; } = null!;
    public virtual Tenant Tenant { get; set; } = null!;
}
