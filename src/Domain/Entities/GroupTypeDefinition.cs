using CleanArchitecture.Domain.Entities;

public class GroupTypeDefinition : BaseAuditableEntity
{
    public Guid GroupTypeDefinitionId { get; set; }
    public Guid? TenantId { get; set; }
    public required string TypeKey { get; set; } // "TEAM", "CUADRILLA", "DEPARTAMENTO"
    public required string DisplayName { get; set; } // "Equipo", "Cuadrilla", "Departamento"
    public string? Description { get; set; }
    public string? Color { get; set; } // Para UI
    public string? Icon { get; set; } // Para UI
    public bool IsSystemDefault { get; set; } = false; // Para tipos predefinidos
    public bool IsActive { get; set; } = true;
    public virtual ICollection<Group> Groups { get; set; } = new List<Group>();

}
