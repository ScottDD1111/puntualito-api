using CleanArchitecture.Domain.Common;
using CleanArchitecture.Domain.Enums;

namespace CleanArchitecture.Domain.Entities;

/// <summary>
/// Unified hourly rate entity supporting hierarchical scope: Tenant > Category > Group > Persona.
/// Rate resolution priority: Persona (most specific) > Category > Group > Tenant (default).
/// </summary>
public class HourlyRate : BaseAuditableEntity
{
    public Guid HourlyRateId { get; set; }

    // Scope fields - TenantId always present for multi-tenancy filtering
    public Guid TenantId { get; set; }
    public Guid? GroupId { get; set; }              // Set for group-level rate override
    public Guid? EmployeeCategoryId { get; set; }   // Set for category-level rate (Junior, Senior, etc.)
    public Guid? PersonaId { get; set; }            // Set for persona-level rate override

    // Rate configuration
    public RateType RateType { get; set; } = RateType.Regular;
    public decimal RatePerHour { get; set; }
    public string Currency { get; set; } = "ARS";

    // Temporal validity
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }  // NULL = currently active

    // Overtime Policy (optional, included in rate resolution)
    public int? OvertimeAfterMinutes { get; set; }
    public decimal? OvertimeMultiplier { get; set; }

    // Flags
    public bool IsActive { get; set; } = true;
    public string? Description { get; set; }

    // Navigation Properties
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Group? Group { get; set; }
    public virtual EmployeeCategory? EmployeeCategory { get; set; }
    public virtual Persona? Persona { get; set; }

    /// <summary>
    /// Determines the scope level for rate resolution priority.
    /// Priority: PERSONA > CATEGORY > GROUP > TENANT
    /// </summary>
    public string GetScopeLevel()
    {
        if (PersonaId.HasValue) return "PERSONA";
        if (EmployeeCategoryId.HasValue) return "CATEGORY";
        if (GroupId.HasValue) return "GROUP";
        return "TENANT";
    }
}
