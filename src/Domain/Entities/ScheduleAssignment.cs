using CleanArchitecture.Domain.Common;
using CleanArchitecture.Domain.Enums;

namespace CleanArchitecture.Domain.Entities;

public class ScheduleAssignment : BaseAuditableEntity
{
    public Guid ScheduleAssignmentId { get; set; }
    public Guid TenantId { get; set; }
    public Guid ShiftTemplateId { get; set; }

    // Mutually exclusive - only one should be set
    public Guid? GroupId { get; set; }
    public Guid? PersonaId { get; set; }

    public WorkDayOfWeek DayOfWeek { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public int Priority { get; set; } = 100;
    public bool IsActive { get; set; } = true;

    // Navigation Properties
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual ShiftTemplate ShiftTemplate { get; set; } = null!;
    public virtual Group? Group { get; set; }
    public virtual Persona? Persona { get; set; }
}
