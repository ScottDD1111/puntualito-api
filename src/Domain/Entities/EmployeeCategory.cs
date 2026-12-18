using CleanArchitecture.Domain.Common;

namespace CleanArchitecture.Domain.Entities;

/// <summary>
/// Categoría de empleado para asignación de tarifas por nivel
/// Ejemplos: Junior, Semi-Senior, Senior, Manager, Director, etc.
/// </summary>
public class EmployeeCategory : BaseAuditableEntity
{
    public Guid EmployeeCategoryId { get; set; }

    public Guid TenantId { get; set; }

    /// <summary>
    /// Nombre de la categoría (ej: "Junior", "Senior")
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Código único dentro del tenant (ej: "JR", "SR")
    /// </summary>
    public string Code { get; set; } = string.Empty;

    /// <summary>
    /// Descripción opcional
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    /// Nivel/orden para ordenamiento (1=más bajo, 10=más alto)
    /// </summary>
    public int Level { get; set; } = 1;

    /// <summary>
    /// Color para mostrar en UI (hex)
    /// </summary>
    public string? Color { get; set; }

    public bool IsActive { get; set; } = true;

    // Navigation
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual ICollection<Persona> Personas { get; set; } = new List<Persona>();
    public virtual ICollection<HourlyRate> HourlyRates { get; set; } = new List<HourlyRate>();
}
