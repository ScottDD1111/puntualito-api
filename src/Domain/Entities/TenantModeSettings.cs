using CleanArchitecture.Domain.Entities;

public class TenantModeSettings : BaseAuditableEntity
{
    public int SettingId { get; set; }
    public Guid TenantId { get; set; }
    public int ModeId { get; set; }
    public int? MaxGroupSize { get; set; }
    public decimal? AutoConfirmThreshold { get; set; }
    public bool OfflineCapabilityEnabled { get; set; } = true;
    public int SyncFrequencyMinutes { get; set; } = 15;
    public int EvidenceRetentionDays { get; set; } = 30;
    public string? CustomConfiguration { get; set; }

    // Navigation properties
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Mode Mode { get; set; } = null!;
    public virtual TenantMode TenantMode { get; set; } = null!; // <-- Agregar esta línea
}
