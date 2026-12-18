using CleanArchitecture.Domain.Common;
using CleanArchitecture.Domain.Enums;

namespace CleanArchitecture.Domain.Entities;

public class AttendanceValidation : BaseAuditableEntity
{
    public Guid ValidationId { get; set; }
    public Guid AttendanceId { get; set; }
    public Guid TenantId { get; set; }
    public AttendanceValidationType ValidationType { get; set; }
    public bool IsValid { get; set; }
    public string ValidationMessage { get; set; } = string.Empty;
    public decimal? ValidationScore { get; set; }
    public string? ValidationDetails { get; set; }

    // Navigation properties
    public virtual Attendance Attendance { get; set; } = null!;
    public virtual Tenant Tenant { get; set; } = null!;
}
