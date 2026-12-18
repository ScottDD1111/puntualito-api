
public class BiometricSettingsSummaryDto
{
    public decimal FacialRecognitionThreshold { get; set; }
    public decimal DeviceBiometricThreshold { get; set; }
    public bool PinFallbackEnabled { get; set; }
    public bool RequirePhotoEvidence { get; set; }
    public bool AllowCustomThresholdsByPerson { get; set; }
    public int BiometricRetryLimit { get; set; }
}
