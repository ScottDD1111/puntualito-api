public record TenantBiometricSettingsDto
{
    public decimal FacialRecognitionThreshold { get; init; } = 0.75m;
    public decimal DeviceBiometricThreshold { get; init; } = 0.80m;
    public bool PinFallbackEnabled { get; init; } = true;
    public bool RequirePhotoEvidence { get; init; } = false;
    public bool AllowCustomThresholdsByPerson { get; init; } = false;
    public decimal MinAllowedThreshold { get; init; } = 0.50m;
    public decimal MaxAllowedThreshold { get; init; } = 0.95m;
    public int BiometricRetryLimit { get; init; } = 3;
}
