using CleanArchitecture.Domain.Common;
using CleanArchitecture.Domain.Enums;

namespace CleanArchitecture.Domain.Entities;

public class AuditLog : BaseEntity
{
    public Guid LogId { get; set; }
    public Guid TenantId { get; set; }
    public Guid? PersonaId { get; set; }
    public LogLevel LogLevel { get; set; } = LogLevel.Info;
    public EventType EventType { get; set; } = EventType.Business;
    public bool Success { get; set; } = true;
    public int? DurationMs { get; set; } // Duración en milisegundos

    // Campos originales
    public required string Action { get; set; } // "MARK_ATTENDANCE", "CREATE_USER", etc.
    public required string EntityType { get; set; } // "User", "Attendance", "Person", etc.
    public Guid? EntityId { get; set; }
    public string? OldValues { get; set; } // JSON de valores anteriores
    public string? NewValues { get; set; } // JSON de valores nuevos
    public required string IpAddress { get; set; }
    public string? UserAgent { get; set; }
    public DateTime Timestamp { get; set; }
    public string? AdditionalData { get; set; } // JSON para datos adicionales

    // Navigation properties
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Persona? Persona { get; set; }
}
