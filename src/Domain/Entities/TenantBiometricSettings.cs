using CleanArchitecture.Domain.Common;

namespace CleanArchitecture.Domain.Entities;

public class TenantBiometricSettings : BaseAuditableEntity
{
    public int SettingId { get; set; }
    public Guid TenantId { get; set; }
    public decimal FacialRecognitionThreshold { get; set; } = 0.75m;
    public decimal DeviceBiometricThreshold { get; set; } = 0.80m;
    public bool PinFallbackEnabled { get; set; } = true;
    public bool RequirePhotoEvidence { get; set; } = false;
    public bool AllowCustomThresholdsByPerson { get; set; } = false;
    public decimal MinAllowedThreshold { get; set; } = 0.50m;
    public decimal MaxAllowedThreshold { get; set; } = 0.95m;
    public int BiometricRetryLimit { get; set; } = 3;
    public Guid? UpdatedBy { get; set; }

    // Navigation property
    public virtual Tenant Tenant { get; set; } = null!;
}
