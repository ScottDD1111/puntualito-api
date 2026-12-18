using CleanArchitecture.Domain.Common;

namespace CleanArchitecture.Domain.Entities;

/// <summary>
/// Junction entity for the many-to-many relationship between Persona and Role.
/// Supports multiple active roles, role expiration, and role priority.
/// </summary>
public class PersonaRole : BaseAuditableEntity
{
    public Guid PersonaRoleId { get; set; }
    public Guid PersonaId { get; set; }
    public int RoleId { get; set; }
    public bool IsActive { get; set; } = true;
    public int Priority { get; set; } = 100;  // Lower = higher priority
    public DateTimeOffset? ExpiresAt { get; set; }
    public DateTimeOffset AssignedAt { get; set; } = DateTimeOffset.UtcNow;
    public string AssignedBy { get; set; } = string.Empty;

    // === NAVIGATION PROPERTIES ===
    public virtual Persona Persona { get; set; } = null!;
    public virtual Role Role { get; set; } = null!;

    // === FACTORY METHOD ===
    public static PersonaRole Create(Guid personaId, int roleId, string assignedBy, int priority = 100, DateTimeOffset? expiresAt = null)
    {
        return new PersonaRole
        {
            PersonaRoleId = Guid.NewGuid(),
            PersonaId = personaId,
            RoleId = roleId,
            AssignedBy = assignedBy,
            Priority = priority,
            ExpiresAt = expiresAt,
            AssignedAt = DateTimeOffset.UtcNow
        };
    }

    // === BUSINESS METHODS ===

    /// <summary>
    /// Checks if this role assignment has expired.
    /// </summary>
    public bool IsExpired() => ExpiresAt.HasValue && ExpiresAt.Value < DateTimeOffset.UtcNow;

    /// <summary>
    /// Checks if this role assignment is valid at a specific date.
    /// </summary>
    public bool IsValidAt(DateTimeOffset date) => IsActive && (!ExpiresAt.HasValue || ExpiresAt.Value > date);
}
