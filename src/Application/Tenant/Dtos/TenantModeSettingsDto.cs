public record TenantModeSettingsDto
{
    public int? MaxGroupSize { get; init; }
    public decimal? AutoConfirmThreshold { get; init; }
    public bool OfflineCapabilityEnabled { get; init; } = true;
    public int SyncFrequencyMinutes { get; init; } = 15;
    public int EvidenceRetentionDays { get; init; } = 30;
    public string? CustomConfiguration { get; init; }
}
