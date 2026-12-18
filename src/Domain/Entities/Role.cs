using CleanArchitecture.Domain.Enums;

namespace CleanArchitecture.Domain.Entities;

public class Role : BaseEntity
{
    // IDENTIFICACIÓN
    public int RoleId { get; set; }
    public required string RoleKey { get; set; }        // "SUPER_ADMIN", "ADMIN", "DIRECTOR", etc.
    public required string Name { get; set; }
    public string Description { get; set; } = string.Empty;
    public string Capabilities { get; set; } = string.Empty;  // JSON para capabilities custom

    // MULTI-TENANCY PARA ROLES
    public Guid? TenantId { get; set; }  // NULL = role del sistema, valor = role custom por tenant

    // JERARQUÍA Y CONTROL
    public int RoleLevel { get; set; } = 999;                  // 0=SUPER, 1=ADMIN, 2=DIRECTOR, etc.
    public TenantScope TenantScope { get; set; } = TenantScope.Tenant;        // "GLOBAL", "TENANT", "GROUP", "SELF"

    // METADATA PARA ESTRATEGIA HÍBRIDA
    public bool IsSystemRole { get; set; } = true;              // true = rol del sistema, false = rol custom
    public bool IsCustomRole { get; set; } = false;             // true = creado por admin, false = predefinido
    public string? CreatedByRoleKey { get; set; }               // Qué rol lo creó (para auditoría)
    public DateTime? ExpiresAt { get; set; }                    // Opcional: roles temporales
    public Guid? CreatedByPersonaId { get; set; }

    // RELATIONSHIPS - SISTEMA DE PERMISOS GRANULAR
    public ICollection<PersonaRole>? PersonaRoles { get; set; }  // Relación con PersonaRole

    // Relaciones para creación de usuarios

    public Persona? CreatedByPersona { get; set; }
    public ICollection<RoleHierarchy>? ParentRoles { get; set; }  // Roles que puede crear
    public ICollection<RoleHierarchy>? ChildRoles { get; set; }   // Roles creados por este

    // RELACIÓN CON TENANT
    public Tenant? Tenant { get; set; }  // Solo para roles custom
    public Role? CreatedByRole { get; set; }  // Relación con el rol que lo creó

    // FACTORY METHODS ACTUALIZADOS
    public static Role CreateSystemRole(string roleKey, string name, int level, TenantScope scope)
    {
        return new Role
        {
            RoleKey = roleKey,
            Name = name,
            RoleLevel = level,
            TenantScope = scope,
            TenantId = null,        // Roles del sistema no tienen tenant
            IsSystemRole = true,
            IsCustomRole = false
        };
    }

    public static Role CreateCustomRole(string roleKey, string name, int level, Guid? tenantId, Guid createdByPersonaId, string createdByRoleKey, TenantScope scope)
    {
        return new Role
        {
            RoleKey = roleKey,
            Name = name,
            RoleLevel = level,
            TenantScope = scope,
            TenantId = tenantId,            // Roles custom pertenecen a un tenant
            CreatedByPersonaId = createdByPersonaId,
            CreatedByRoleKey = createdByRoleKey,
            IsSystemRole = false,
            IsCustomRole = true
        };
    }

    // BUSINESS RULES ACTUALIZADAS
    public bool CanCreateRole(Role targetRole) => RoleLevel < targetRole.RoleLevel;
    public bool IsGlobalScope() => TenantScope == TenantScope.Global;
    public bool IsTenantScope() => TenantScope == TenantScope.Tenant;
    public bool IsGroupScope() => TenantScope == TenantScope.Group;
    public bool IsSelfScope() => TenantScope == TenantScope.Self;

    // BUSINESS RULES PARA HÍBRIDO
    public bool IsSystemRoleType() => TenantId == null && IsSystemRole;
    public bool IsTenantSpecific() => TenantId.HasValue;
    public bool CanBeUsedByTenant(Guid tenantId) => TenantId == null || TenantId == tenantId;
    public bool CanBeModifiedBy(string roleKey) => IsCustomRole && CreatedByRoleKey == roleKey;
    public bool IsExpired() => ExpiresAt.HasValue && ExpiresAt.Value < DateTime.UtcNow;

    public bool CanCreateCustomRoles() => RoleLevel <= 3; // Solo hasta nivel 3 pueden crear roles
    public bool CanAssignRole(Role targetRole, Guid userTenantId) =>
        CanBeUsedByTenant(userTenantId) && !IsExpired() && targetRole.RoleLevel > RoleLevel;
}
