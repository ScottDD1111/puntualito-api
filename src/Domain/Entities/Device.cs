using CleanArchitecture.Domain.Enums;
namespace CleanArchitecture.Domain.Entities;
public class Device : BaseAuditableEntity
{
    public Guid DeviceId { get; set; }  // PK (autogenerado)
    public Guid TenantId { get; set; }

    // 🔄 CAMBIAR: DeviceKey → PhysicalDeviceId
    public required string PhysicalDeviceId { get; set; }  // UUID del dispositivo físico

    public required string Name { get; set; }
    public string? Description { get; set; }
    public required string DeviceType { get; set; } // "TABLET", "KIOSK", "MOBILE"
    public bool IsActive { get; set; } = true;
    public bool RequiresBiometric { get; set; } = false;
    public bool SupportsOffline { get; set; } = true;
    public DateTime? LastSeen { get; set; }
    public string? CurrentVersion { get; set; }
    public string? IpAddress { get; set; }

    // Campos adicionales
    public Guid? AssignedPersonaId { get; set; }  // FK hacia Persona.PersonaId
    public string Platform { get; set; } = string.Empty;  // "iOS", "Android"
    public string Model { get; set; } = string.Empty;  // "iPhone 12", "Samsung Galaxy"
    public bool IsApproved { get; set; } = true;  // Auto-aprobado en SELF_SERVICE

    // Biometric terminal fields
    public decimal? GeoLat { get; set; }
    public decimal? GeoLng { get; set; }
    public string? ApiKey { get; set; }
    public string? Timezone { get; set; } // e.g. "America/Montevideo"
    public Guid? GroupId { get; set; } // Grupo asignado al terminal
    public DateTime? LastSyncAt { get; set; }
    public int? ClockSkewSeconds { get; set; }
    public bool ClockSkewDetected { get; set; } = false;

    // Navigation properties
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Persona? AssignedPersona { get; set; }  // Persona assigned to device
}
