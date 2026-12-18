using CleanArchitecture.Domain.Common;

namespace CleanArchitecture.Domain.Entities;

public class RoleHierarchy : BaseEntity
{
    // COMPOSITE KEY
    public required string ParentRoleKey { get; set; }  // Quien puede crear
    public required string ChildRoleKey { get; set; }   // Que puede crear

    // AUDITORÍA
    public Guid? CreatedByPersonaId { get; set; }

    // RELATIONSHIPS
    public Role? ParentRole { get; set; }
    public Role? ChildRole { get; set; }
    public Persona? CreatedByPersona { get; set; }

    // FACTORY METHOD
    public static RoleHierarchy Create(string parentRoleKey, string childRoleKey, Guid? createdBy = null)
    {
        return new RoleHierarchy
        {
            ParentRoleKey = parentRoleKey,
            ChildRoleKey = childRoleKey,
            CreatedByPersonaId = createdBy
        };
    }

    // BUSINESS RULES
    public bool IsValid()
    {
        return !string.IsNullOrEmpty(ParentRoleKey) &&
               !string.IsNullOrEmpty(ChildRoleKey) &&
               ParentRoleKey != ChildRoleKey;
    }
}
