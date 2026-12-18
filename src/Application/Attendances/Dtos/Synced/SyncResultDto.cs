public class SyncResultDto
{
    public string LocalId { get; set; } = string.Empty;
    public Guid ClientGeneratedId { get; set; }
    public Guid? ServerId { get; set; }

    // MEJORA 6: Estados más descriptivos
    public SyncResultStatus Status { get; set; }
    public string? ErrorMessage { get; set; }
    public DateTime ProcessedAt { get; set; }

    // Para debugging
    public Dictionary<string, object>? ValidationDetails { get; set; }
}
