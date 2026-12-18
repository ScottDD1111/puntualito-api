public class AttendanceSyncRequest
{
    public Guid PersonId { get; set; }
    public string PhysicalDeviceId { get; set; } = string.Empty; // Para validación de seguridad
    public DateTime LastSyncTimestamp { get; set; }
    public List<AttendanceUploadDto> PendingUploads { get; set; } = new();
}
