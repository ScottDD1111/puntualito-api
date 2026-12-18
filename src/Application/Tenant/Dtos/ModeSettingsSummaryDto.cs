public class ModeSettingsSummaryDto
{
    public string ModeKey { get; set; } = string.Empty;
    public string ModeName { get; set; } = string.Empty;
    public bool IsEnabled { get; set; }
    public int? MaxGroupSize { get; set; }
    public decimal? AutoConfirmThreshold { get; set; }
    public bool OfflineCapabilityEnabled { get; set; }
    public int SyncFrequencyMinutes { get; set; }
    public int EvidenceRetentionDays { get; set; }
}
