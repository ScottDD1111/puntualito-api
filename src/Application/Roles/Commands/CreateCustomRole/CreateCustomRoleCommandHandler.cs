using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Enums;
using CleanArchitecture.Domain.Extensions;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Application.Features.Roles.Commands.CreateCustomRole;

public class CreateCustomRoleCommandHandler : IRequestHandler<CreateCustomRoleCommand, CreateCustomRoleResult>
{
    private readonly IApplicationDbContext _context;
    private readonly ICurrentUserService _currentUserService;
    private readonly IAppLogger _logger;
    private readonly IRolePermissionService _permissionService;

    public CreateCustomRoleCommandHandler(
        IApplicationDbContext context,
        ICurrentUserService currentUserService,
        IAppLogger logger,
        IRolePermissionService permissionService)
    {
        _context = context;
        _currentUserService = currentUserService;
        _logger = logger;
        _permissionService = permissionService;
    }

    public async Task<CreateCustomRoleResult> Handle(CreateCustomRoleCommand request, CancellationToken cancellationToken)
    {
        try
        {
            // 1. Obtener usuario actual
            var currentUserId = _currentUserService.PersonaId
                ?? throw new UnauthorizedAccessException("Usuario no autenticado");

            if (!Guid.TryParse(currentUserId, out var currentUserGuid))
                throw new UnauthorizedAccessException("ID de usuario inválido");

            var currentUser = await _context.Personas
                .FirstOrDefaultAsync(u => u.PersonaId == currentUserGuid, cancellationToken)
                ?? throw new UnauthorizedAccessException("Usuario no encontrado");

            // 2. ✅ CAMBIO: Validar que puede crear roles usando el servicio
            if (!await _permissionService.CanManageUsersAsync(currentUserGuid))
            {
                return CreateCustomRoleResult.Failure("No tiene permisos para crear roles personalizados");
            }

            // 3. ✅ CAMBIO: Obtener el rol primario para validaciones de jerarquía
            var currentUserRoles = await _permissionService.GetUserActiveRolesAsync(currentUserGuid);
            var primaryRole = await GetPrimaryRoleAsync(currentUserGuid, cancellationToken);
            
            if (primaryRole == null)
            {
                return CreateCustomRoleResult.Failure("No se pudo determinar el rol principal del usuario");
            }

            // 4. Validar jerarquía de nivel
            if (request.RoleLevel <= primaryRole.RoleLevel)
            {
                return CreateCustomRoleResult.Failure(
                    $"Solo puede crear roles de nivel superior a {primaryRole.RoleLevel}");
            }

            // 5. Validar scope no más amplio que el actual
            var requestedScope = TenantScopeExtensions.FromString(request.TenantScope.ToString());
            if (requestedScope.IsMorePermissive(primaryRole.TenantScope))
            {
                return CreateCustomRoleResult.Failure(
                    $"No puede crear roles con scope más amplio que {primaryRole.TenantScope.ToStringValue()}");
            }

            // 6. Determinar tenant destino
            Guid? targetTenantId = currentUser.TenantId;

            // Si es SUPER_ADMIN, rol global
            if (await _permissionService.HasRoleAsync(currentUserGuid, "SUPER_ADMIN"))
            {
                targetTenantId = null;
            }

            // 7. Validar que RoleKey es único en el ámbito (global o tenant)
            var roleExists = await _context.Roles
                .AnyAsync(r => r.RoleKey == request.RoleKey &&
                             (r.TenantId == targetTenantId || r.TenantId == null),
                          cancellationToken);

            if (roleExists)
            {
                return CreateCustomRoleResult.Failure(
                    $"Ya existe un rol con la clave '{request.RoleKey}'");
            }

            // 8. Validar límites de tenant
            if (targetTenantId != null)
            {
                var customRoleCount = await _context.Roles
                    .CountAsync(r => r.TenantId == targetTenantId && r.IsCustomRole, cancellationToken);

                const int maxCustomRoles = 10;
                if (customRoleCount >= maxCustomRoles)
                {
                    return CreateCustomRoleResult.Failure(
                        $"Máximo de {maxCustomRoles} roles personalizados alcanzado");
                }
            }

            // 9. ✅ CAMBIO: Crear rol custom sin propiedades Can* (se manejará con permisos granulares)
            var customRole = Role.CreateCustomRole(
                roleKey: request.RoleKey,
                name: request.Name,
                level: request.RoleLevel,
                tenantId: targetTenantId,
                createdByPersonaId: currentUser.PersonaId,
                createdByRoleKey: primaryRole.RoleKey,
                scope: requestedScope);

            // Asignar propiedades básicas
            customRole.Description = request.Description;
            customRole.ExpiresAt = request.ExpiresAt;

            _context.Roles.Add(customRole);

            // 10. Crear jerarquía automática
            var hierarchy = RoleHierarchy.Create(
                parentRoleKey: primaryRole.RoleKey,
                childRoleKey: request.RoleKey,
                createdBy: currentUser.PersonaId);

            _context.RoleHierarchies.Add(hierarchy);

            await _context.SaveChangesAsync(cancellationToken);

          

            // ✅ CAMBIO: Sin warnings de permisos Can* ya que no existen
            var warnings = new List<string>
            {
                "Los permisos específicos se configurarán mediante el sistema granular de permisos"
            };

            return CreateCustomRoleResult.Success(customRole.RoleId, customRole.RoleKey, warnings);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating custom role {RoleKey}", typeof(CreateCustomRoleCommandHandler), request.RoleKey);
            return CreateCustomRoleResult.Failure("Error interno al crear el rol");
        }
    }

    // ✅ NUEVO: Método helper para obtener el rol primario
    private async Task<Role?> GetPrimaryRoleAsync(Guid userId, CancellationToken cancellationToken)
    {
        // Obtener el rol con mayor prioridad (menor número = mayor prioridad)
        var userRole = await _context.Personas
            .Where(u => u.PersonaId == userId)
            .SelectMany(u => u.PersonaRoles!)
            .Where(ur => ur.IsActive && !ur.IsExpired())
            .OrderBy(ur => ur.Priority)
            .Include(ur => ur.Role)
            .FirstOrDefaultAsync(cancellationToken);

        return userRole?.Role;
    }
}
