using CleanArchitecture.Domain.Common;
using CleanArchitecture.Domain.Enums;

namespace CleanArchitecture.Domain.Entities;

public class AttendanceState : BaseAuditableEntity
{
    public int StateId { get; set; }
    public Guid PersonaId { get; set; }
    public Guid TenantId { get; set; }
    public AttendanceCurrentState CurrentState { get; set; } = AttendanceCurrentState.OUT;
    public DateTime LastUpdate { get; set; }
    public int SessionCount { get; set; } = 0;
    public int TotalWorkedMinutes { get; set; } = 0;
    public DateTime? LastCheckInTime { get; set; }
    public DateTime? LastCheckOutTime { get; set; }
    public DateOnly WorkDate { get; set; }

    // Navigation properties
    public virtual Persona Persona { get; set; } = null!;
    public virtual Tenant Tenant { get; set; } = null!;
}
