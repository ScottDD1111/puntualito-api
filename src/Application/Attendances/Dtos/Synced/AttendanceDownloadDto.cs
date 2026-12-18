using CleanArchitecture.Domain.Enums;

public class AttendanceDownloadDto
{
    public Guid AttendanceId { get; set; }
    public Guid PersonId { get; set; }
    public AttendanceType AttendanceType { get; set; }
    public DateTime Timestamp { get; set; }
    public AttendanceStatus Status { get; set; }
    public decimal GeoLat { get; set; }
    public decimal GeoLng { get; set; }
    public bool IsGeoValid { get; set; }
    /// <summary>Null cuando no hubo verificacion, que hoy es siempre.</summary>
    public bool? BiometricPassed { get; set; }

    // MEJORA 2: Soft delete
    public DateTime? DeletedAt { get; set; }
    public DateTime LastModified { get; set; } // Para detectar cambios

    // MEJORA 6: Información enriquecida
    public string? ValidationMessage { get; set; }
}
