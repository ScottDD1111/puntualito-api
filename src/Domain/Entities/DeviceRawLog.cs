namespace CleanArchitecture.Domain.Entities;

public class DeviceRawLog
{
    public Guid DeviceRawLogId { get; set; }
    public string DeviceSerialNumber { get; set; } = string.Empty;
    public Guid? DeviceId { get; set; }
    public Guid? TenantId { get; set; }
    public string TableType { get; set; } = string.Empty; // ATTLOG, OPERLOG, FIRST_FINGER
    public string RawBody { get; set; } = string.Empty;
    public int RecordCount { get; set; }
    public DateTime ReceivedAt { get; set; }
    public int? ClockSkewSeconds { get; set; }
    public bool Processed { get; set; } = false;
    public DateTime? ProcessedAt { get; set; }
    public int ProcessedCount { get; set; }
    public int ErrorCount { get; set; }
    public string? ErrorDetails { get; set; }
}
