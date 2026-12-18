using CleanArchitecture.Domain.Common;

namespace CleanArchitecture.Domain.Entities;

public class Group : BaseAuditableEntity
{
    public Guid GroupId { get; set; }
    public Guid TenantId { get; set; }
    public required string Name { get; set; }
    public Guid GroupTypeDefinitionId { get; set; }
    public Guid? ParentGroupId { get; set; }
    public required Guid DirectorPersonaId { get; set; }  // Director (Persona) required
    public Guid? LeaderPersonaId { get; set; }             // Leader (Persona) optional
    public string? ModeKey { get; set; }               
    public bool IsActive { get; set; } = true;

    // Navigation Properties
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual GroupTypeDefinition GroupTypeDefinition { get; set; } = null!;
    public virtual Persona Director { get; set; } = null!;  // Director (Persona) required
    public virtual Persona? Leader { get; set; }             // Leader (Persona) optional
    public virtual Mode? Mode { get; set; }             
    public virtual Group? ParentGroup { get; set; }

    // Collection Navigation Properties
    public virtual ICollection<Group> ChildGroups { get; set; } = new List<Group>();
    public virtual ICollection<Persona> Members { get; set; } = new List<Persona>();
    public virtual ICollection<Attendance> Attendances { get; set; } = new List<Attendance>();
    public virtual ICollection<GroupLocation> Locations { get; set; } = new List<GroupLocation>();
}
