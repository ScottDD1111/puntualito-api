using CleanArchitecture.Domain.Common;
using CleanArchitecture.Domain.Enums;

namespace CleanArchitecture.Domain.Entities;

public class PersonAuthMethod : BaseAuditableEntity
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid PersonaId { get; set; }
    public AuthenticationMethod AuthMethod { get; set; }
    public bool IsEnabled { get; set; } = true;
    public bool IsPrimary { get; set; } = false;
    public string? AuthData { get; set; } // Hash de PIN, referencia biométrica, etc.
    public DateTime? LastUsed { get; set; }
    public int FailedAttempts { get; set; } = 0;
    public DateTime? LockedUntil { get; set; }

    // Navigation properties
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Persona Persona { get; set; } = null!;
}
