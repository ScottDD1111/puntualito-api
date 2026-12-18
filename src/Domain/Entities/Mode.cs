// ===============================================================================
// 2. Mode.cs - Catálogo de modos disponibles (SELF_SERVICE, SUPERVISOR_ASSISTED, etc.)
// ===============================================================================
using CleanArchitecture.Domain.Common;

namespace CleanArchitecture.Domain.Entities;

public class Mode : BaseEntity
{
    public int ModeId { get; set; }
    public required string ModeKey { get; set; } // "SELF_SERVICE", "SUPERVISOR_ASSISTED", etc.
    public required string Name { get; set; }
    public string? Description { get; set; }
    public required string RequiredCapabilities { get; set; } // JSON de capabilities requeridas
    public bool IsSystemMode { get; set; } = false;
    public bool IsActive { get; set; } = true;
}
