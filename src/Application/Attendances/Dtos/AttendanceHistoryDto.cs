using CleanArchitecture.Domain.Enums;

public class AttendanceHistoryDto
{
    public Guid AttendanceId { get; set; }
    public Guid PersonId { get; set; }
    public string PersonName { get; set; } = string.Empty;
    public string PersonDocumentNumber { get; set; } = string.Empty;
    public Guid GroupId { get; set; }
    public string GroupName { get; set; } = string.Empty;
    public int AttendanceType { get; set; }
    public int Status { get; set; }
    public DateTime Timestamp { get; set; }
    public decimal GeoLat { get; set; }
    public decimal GeoLng { get; set; }
    public bool IsGeoValid { get; set; }
    public decimal GeoDistanceMeters { get; set; }
    /// <summary>Null cuando no hubo verificacion, que hoy es siempre.</summary>
    public bool? BiometricPassed { get; set; }
    /// <summary>Null cuando no hubo verificacion, que hoy es siempre. Ver Attendance.</summary>
    public decimal? BiometricConfidence { get; set; }
    public string PhysicalDeviceId { get; set; } = string.Empty;
    public DateTime? SyncedAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public AuthenticationMethod AuthenticationMethod { get; set; } // ← Debe ser 2 para Face

}
