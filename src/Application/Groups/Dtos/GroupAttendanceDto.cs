namespace CleanArchitecture.Application.Features.Groups.Queries.GetGroupAttendances;

public class GroupAttendanceDto
{
    public Guid AttendanceId { get; set; }
    public Guid PersonId { get; set; }
    public string PersonFullName { get; set; } = string.Empty;
    public DateTime Timestamp { get; set; }
    public string AttendanceType { get; set; } = string.Empty; // "CheckIn" o "CheckOut"
    public string AuthenticationMethod { get; set; } = string.Empty; // "Manual", "Biometric", etc.
    public string PhysicalDeviceId { get; set; } = string.Empty;  // 🔄 CAMBIO
    public string Status { get; set; } = string.Empty; // "Synced", "Pending", etc.
    /// <summary>Null cuando no hubo verificacion, que hoy es siempre.</summary>
    public bool? BiometricPassed { get; set; }
    public bool IsGeoValid { get; set; }
    public DateTime CreatedAt { get; set; }
}
