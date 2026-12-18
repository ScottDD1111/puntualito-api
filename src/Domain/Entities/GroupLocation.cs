// 5. GroupLocation.cs - Ubicaciones autorizadas por grupo
// ===============================================================================
using CleanArchitecture.Domain.Common;

namespace CleanArchitecture.Domain.Entities;

public class GroupLocation : BaseAuditableEntity
{
    public Guid LocationId { get; set; }
    public Guid TenantId { get; set; }
    public Guid GroupId { get; set; }
    public required string Name { get; set; }
    public string? Description { get; set; }
    public decimal Latitude { get; set; }
    public decimal Longitude { get; set; }
    public int RadiusMeters { get; set; } = 100;
    public bool IsActive { get; set; } = true;
    public bool IsDefault { get; set; } = false;

    // Navigation properties
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Group Group { get; set; } = null!;
}
