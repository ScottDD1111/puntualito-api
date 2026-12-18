// ===============================================================================
// 8. LeaveRequest.cs - Solicitudes de permisos y ausencias
// ===============================================================================
using CleanArchitecture.Domain.Common;

namespace CleanArchitecture.Domain.Entities;

public class LeaveRequest : BaseAuditableEntity
{
    public Guid RequestId { get; set; }
    public Guid TenantId { get; set; }
    public Guid PersonaId { get; set; }
    public Guid RequestedByPersonaId { get; set; }
    public Guid? ApprovedByPersonaId { get; set; }
    public required string LeaveType { get; set; } // "VACATION", "SICK", "PERSONAL", etc.
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public TimeOnly? StartTime { get; set; } // Para permisos parciales
    public TimeOnly? EndTime { get; set; }
    public required string Reason { get; set; }
    public required string Status { get; set; } // "PENDING", "APPROVED", "REJECTED", "CANCELLED"
    public string? ApprovalComments { get; set; }
    public DateTime? ApprovedAt { get; set; }
    public Guid? EvidenceFileId { get; set; }

    // Navigation properties
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Persona Persona { get; set; } = null!;
    public virtual Persona RequestedByPersona { get; set; } = null!;
    public virtual Persona? ApprovedByPersona { get; set; }
    public virtual File? EvidenceFile { get; set; }
}
