using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Infrastructure.Services;

public class RolePermissionService : IRolePermissionService
{
    private readonly IApplicationDbContext _context;

    public RolePermissionService(IApplicationDbContext context)
    {
        _context = context;
    }

    // ========================================
    // FASE 1: IMPLEMENTACIÓN USANDO ROLES ACTUALES - CORREGIDA
    // ========================================

    public async Task<bool> HasRoleAsync(Guid userId, string roleKey)
    {
        // ✅ CORREGIDO: Reemplazar IsExpired() con lógica SQL traducible
        return await _context.PersonaRoles
            .Where(ur => ur.PersonaId == userId
                && ur.IsActive
                && (ur.ExpiresAt == null || ur.ExpiresAt > DateTimeOffset.UtcNow))
            .AnyAsync(ur => ur.Role!.RoleKey == roleKey);
    }

    public async Task<bool> HasAnyRoleAsync(Guid userId, params string[] roleKeys)
    {
        // ✅ CORREGIDO: Consulta directa a UserRoles
        return await _context.PersonaRoles
            .Where(ur => ur.PersonaId == userId
                && ur.IsActive
                && (ur.ExpiresAt == null || ur.ExpiresAt > DateTimeOffset.UtcNow))
            .AnyAsync(ur => roleKeys.Contains(ur.Role!.RoleKey));
    }

    public async Task<IEnumerable<string>> GetUserActiveRolesAsync(Guid userId)
    {
        // ✅ CORREGIDO: Consulta directa a UserRoles
        return await _context.PersonaRoles
            .Where(ur => ur.PersonaId == userId
                && ur.IsActive
                && (ur.ExpiresAt == null || ur.ExpiresAt > DateTimeOffset.UtcNow))
            .Select(ur => ur.Role!.RoleKey)
            .ToListAsync();
    }

    public async Task<bool> CanCreateGroupsAsync(Guid userId)
    {
        // Lógica específica: ADMIN, DIRECTOR, LEADER pueden crear grupos
        return await HasAnyRoleAsync(userId, "SUPER_ADMIN", "ADMIN", "DIRECTOR", "LEADER");
    }

    public async Task<bool> CanManageUsersAsync(Guid userId)
    {
        // Lógica específica: Solo ADMIN y DIRECTOR pueden gestionar usuarios
        return await HasAnyRoleAsync(userId, "SUPER_ADMIN", "ADMIN", "DIRECTOR");
    }

    public async Task<bool> CanLeadGroupsAsync(Guid userId)
    {
        // Lógica específica: ADMIN, DIRECTOR, LEADER pueden liderar
        return await HasAnyRoleAsync(userId, "SUPER_ADMIN", "ADMIN", "DIRECTOR", "LEADER");
    }

    public async Task<bool> IsLeaderRoleAsync(Guid userId)
    {
        return await HasRoleAsync(userId, "LEADER");
    }

    // ========================================
    // Reglas de alcance, por rol. Antes habia abajo un sistema de permisos granular
    // (ver knowledge/vocabulario-de-permisos.md); se retiro el 2026-10-11.
    // ========================================

    public async Task<bool> CanCreateUserAsync(Guid creatorUserId, string targetRoleKey)
    {
        var creatorRoles = await GetUserActiveRolesAsync(creatorUserId);

        // Lógica simplificada: 
        // SUPER_ADMIN puede crear cualquier rol
        // ADMIN puede crear DIRECTOR, LEADER, WORKER
        // DIRECTOR puede crear LEADER, WORKER
        // LEADER puede crear WORKER

        if (creatorRoles.Contains("SUPER_ADMIN")) return true;

        if (creatorRoles.Contains("ADMIN"))
            return targetRoleKey is "DIRECTOR" or "LEADER" or "WORKER";

        if (creatorRoles.Contains("DIRECTOR"))
            return targetRoleKey is "LEADER" or "WORKER";

        if (creatorRoles.Contains("LEADER"))
            return targetRoleKey is "WORKER";

        return false;
    }

    public async Task<bool> CanAccessTenantAsync(Guid userId, Guid tenantId)
    {
        // Verificar si el usuario pertenece al tenant o es SUPER_ADMIN
        var user = await _context.Personas
            .FirstOrDefaultAsync(u => u.PersonaId == userId);

        if (user == null) return false;

        // SUPER_ADMIN puede acceder a cualquier tenant
        if (await HasRoleAsync(userId, "SUPER_ADMIN")) return true;

        // Usuario debe pertenecer al tenant
        return user.TenantId == tenantId;
    }

    public async Task<bool> CanAccessGroupAsync(Guid userId, Guid groupId)
    {
        // Verificar si el usuario puede acceder al grupo
        var group = await _context.Groups
            .FirstOrDefaultAsync(g => g.GroupId == groupId);

        if (group == null) return false;

        return await CanAccessTenantAsync(userId, group.TenantId);
    }
}
