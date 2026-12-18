namespace CleanArchitecture.Application.Common.Interfaces;

/// <summary>
/// Decide acceso por ROL. No hay permisos granulares: el sistema de permisos se retiro el
/// 2026-10-11 porque estaba a medio cablear —el resolvedor era un switch de tres llaves que
/// devolvia false para todo lo demas, y nunca consultaba la tabla RolePermissions—. Su unico
/// efecto real era que nadie podia sincronizar la asistencia de otra persona.
///
/// El vocabulario de los 26 permisos quedo en knowledge/vocabulario-de-permisos.md.
/// Si vuelve: una sola implementacion, que lea la tabla, con un test que lo fije.
/// </summary>
public interface IRolePermissionService
{
    // ✅ FASE 1: Métodos básicos usando roles actuales (implementación inmediata)
    Task<bool> HasRoleAsync(Guid userId, string roleKey);
    Task<bool> HasAnyRoleAsync(Guid userId, params string[] roleKeys);
    Task<IEnumerable<string>> GetUserActiveRolesAsync(Guid userId);
    Task<bool> CanCreateGroupsAsync(Guid userId);
    Task<bool> CanManageUsersAsync(Guid userId);
    Task<bool> CanLeadGroupsAsync(Guid userId);
    Task<bool> IsLeaderRoleAsync(Guid userId);

    // ✅ FASE 2: Métodos granulares (implementación futura con sistema completo)
    Task<bool> CanCreateUserAsync(Guid creatorUserId, string targetRoleKey);
    Task<bool> CanAccessTenantAsync(Guid userId, Guid tenantId);
    Task<bool> CanAccessGroupAsync(Guid userId, Guid groupId);
    
    // ✅ FASE 3: Métodos avanzados (implementación futura)
}
