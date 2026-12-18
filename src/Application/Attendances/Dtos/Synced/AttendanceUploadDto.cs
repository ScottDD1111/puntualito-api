using CleanArchitecture.Domain.Enums;

public class AttendanceUploadDto
{
    // MEJORA 4: Idempotencia
    public Guid ClientGeneratedId { get; set; } // Generado en Flutter, único
    public string LocalId { get; set; } = string.Empty; // ID en SQLite local

    // Datos principales
    public Guid PersonId { get; set; }
    public AttendanceType AttendanceType { get; set; }
    public DateTime Timestamp { get; set; }
    public decimal GeoLat { get; set; }
    public decimal GeoLng { get; set; }
    public decimal GeoAccuracy { get; set; }
    public bool IsGeoValid { get; set; }
    /// <summary>Lo que AFIRMA el cliente. El servidor ya no lo guarda como si lo hubiera medido.</summary>
    public decimal? BiometricConfidence { get; set; }
    /// <summary>Lo que AFIRMA el cliente. El servidor ya no lo guarda como propio.</summary>
    public bool? BiometricPassed { get; set; }

    // 🔄 CAMBIAR: DeviceId → PhysicalDeviceId
    public string PhysicalDeviceId { get; set; } = string.Empty;

    public AuthenticationMethod AuthenticationMethod { get; set; }

    // MEJORA 1: Estado en Flutter
    public SyncStatus SyncStatus { get; set; } = SyncStatus.Pending;

    // MEJORA 2: Soft delete (para futuras correcciones)
    public DateTime? DeletedAt { get; set; }
    public string? DeletionReason { get; set; }
}
