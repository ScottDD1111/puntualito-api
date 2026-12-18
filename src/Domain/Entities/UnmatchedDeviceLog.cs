namespace CleanArchitecture.Domain.Entities;

public class UnmatchedDeviceLog
{
    public Guid UnmatchedDeviceLogId { get; set; }
    public string DeviceSerialNumber { get; set; } = string.Empty;
    public Guid? DeviceId { get; set; }
    public Guid? TenantId { get; set; }
    public string Pin { get; set; } = string.Empty;
    public DateTime DeviceTimestamp { get; set; }
    public string RawLine { get; set; } = string.Empty;
    public string Reason { get; set; } = string.Empty; // PIN_NOT_FOUND, DEVICE_NOT_REGISTERED
    public bool Resolved { get; set; } = false;
    public DateTime? ResolvedAt { get; set; }
    public Guid? ResolvedPersonaId { get; set; }
    public DateTime CreatedAt { get; set; }
}
