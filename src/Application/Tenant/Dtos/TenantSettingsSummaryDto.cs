public class TenantSettingsSummaryDto
{
    public BiometricSettingsSummaryDto BiometricSettings { get; set; } = null!;
    public GeolocationSettingsSummaryDto GeolocationSettings { get; set; } = null!;
    public List<ModeSettingsSummaryDto> ModeSettings { get; set; } = new();
}
