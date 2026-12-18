// ===============================================================================
// 3. TenantMode.cs - Modos habilitados por tenant
// ===============================================================================
using CleanArchitecture.Domain.Common;

namespace CleanArchitecture.Domain.Entities;

public class TenantMode : BaseAuditableEntity
{
    public int Id { get; set; }
    public Guid TenantId { get; set; }
    public int ModeId { get; set; }
    public bool IsEnabled { get; set; } = true;
    public int Priority { get; set; } = 1; // Para ordenar modos disponibles

    // Navigation properties
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Mode Mode { get; set; } = null!;
}
