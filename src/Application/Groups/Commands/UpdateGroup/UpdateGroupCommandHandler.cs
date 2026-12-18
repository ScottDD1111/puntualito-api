// src/Application/Features/Groups/Commands/UpdateGroup/UpdateGroupCommandHandler.cs
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Groups.Dtos;
using CleanArchitecture.Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Application.Features.Groups.Commands.UpdateGroup;

public class UpdateGroupCommandHandler : IRequestHandler<UpdateGroupCommand, UpdateGroupResult>
{
    private readonly IApplicationDbContext _context;
    private readonly IUser _currentUserService;
    private readonly IAppLogger _logger;
    private readonly IRolePermissionService _permissionService;
    private readonly IGroupModeService _groupModeService;  // ⭐ NUEVO

    public UpdateGroupCommandHandler(
        IApplicationDbContext context,
        IUser currentUserService,
        IAppLogger logger,
        IRolePermissionService permissionService,
        IGroupModeService groupModeService)  // ⭐ NUEVO
    {
        _context = context;
        _currentUserService = currentUserService;
        _logger = logger;
        _permissionService = permissionService;
        _groupModeService = groupModeService;  // ⭐ NUEVO
    }

    public async Task<UpdateGroupResult> Handle(UpdateGroupCommand request, CancellationToken cancellationToken)
    {
        try
        {
            _logger.LogInformation("Updating group {GroupId}", typeof(UpdateGroupCommandHandler), request.GroupId);

            // 1. Validar autenticación
            var currentUserId = _currentUserService.PersonaId;
            if (string.IsNullOrEmpty(currentUserId) || !Guid.TryParse(currentUserId, out var currentUserGuid))
            {
                return UpdateGroupResult.Failure("Usuario no autenticado");
            }

            var currentUser = await _context.Personas
                .Include(u => u.Tenant)
                .FirstOrDefaultAsync(u => u.PersonaId == currentUserGuid, cancellationToken);

            if (currentUser == null)
            {
                return UpdateGroupResult.Failure("Usuario actual no encontrado");
            }

            // 2. Validar permisos
            var userRoles = await _permissionService.GetUserActiveRolesAsync(currentUserGuid);
            var canUpdateGroups = userRoles.Contains("ADMIN") || userRoles.Contains("SUPER_ADMIN");

            if (!canUpdateGroups)
            {
                return UpdateGroupResult.Failure("Solo administradores pueden actualizar grupos");
            }

            // 3. Buscar el grupo existente
            var existingGroup = await _context.Groups
                .Include(g => g.Director)      // ← NUEVO: Incluir Director
                .Include(g => g.Leader)
                .Include(g => g.ParentGroup)
                .Include(g => g.Mode)          // ⭐ NUEVO: Incluir Mode
                .FirstOrDefaultAsync(g => g.GroupId == request.GroupId, cancellationToken);

            if (existingGroup == null)
            {
                return UpdateGroupResult.Failure($"El grupo con ID {request.GroupId} no existe");
            }

            // 4. Validar que el grupo pertenece al tenant correcto
            Guid targetTenantId = currentUser.TenantId ?? existingGroup.TenantId;

            if (existingGroup.TenantId != targetTenantId)
            {
                return UpdateGroupResult.Failure("No tiene permisos para actualizar este grupo");
            }

            // ⭐ 4.5. Validar ModeKey (si se especifica o cambió)
            string? validatedModeKey = null;
            string? modeName = null;

            if (!string.IsNullOrEmpty(request.ModeKey))
            {
                var isModeValid = await _groupModeService.ValidateGroupModeAsync(targetTenantId, request.ModeKey, cancellationToken);
                if (!isModeValid)
                {
                    return UpdateGroupResult.Failure($"El modo '{request.ModeKey}' no está habilitado para esta organización");
                }

                validatedModeKey = request.ModeKey;

                // Obtener nombre del modo para la respuesta
                var mode = await _context.Modes
                    .FirstOrDefaultAsync(m => m.ModeKey == request.ModeKey, cancellationToken);
                modeName = mode?.Name;
            }
            else
            {
                // Si ModeKey es null o empty, se permite (remover modo del grupo)
                validatedModeKey = null;
                modeName = null;
            }

            // 5. Validar que el nuevo nombre no esté en uso (si cambió)
            if (existingGroup.Name.ToLower() != request.Name.ToLower())
            {
                var nameExists = await _context.Groups
                    .AnyAsync(g => g.TenantId == targetTenantId &&
                                  g.Name.ToLower() == request.Name.ToLower() &&
                                  g.GroupId != request.GroupId, cancellationToken);

                if (nameExists)
                {
                    return UpdateGroupResult.Failure($"Ya existe un grupo con el nombre '{request.Name}' en esta organización");
                }
            }

            // 6. Validar grupo padre (si cambió)
            Group? parentGroup = null;
            if (request.ParentGroupId.HasValue)
            {
                parentGroup = await _context.Groups
                    .FirstOrDefaultAsync(g => g.GroupId == request.ParentGroupId.Value &&
                                             g.TenantId == targetTenantId &&
                                             g.IsActive, cancellationToken);

                if (parentGroup == null)
                {
                    return UpdateGroupResult.Failure("El grupo padre especificado no existe o no pertenece a esta organización");
                }

                // Evitar referencias circulares
                if (await WouldCreateCircularReference(request.GroupId, request.ParentGroupId.Value, cancellationToken))
                {
                    return UpdateGroupResult.Failure("No se puede crear una referencia circular en la jerarquía de grupos");
                }
            }

            // 7. Validar GroupTypeDefinition (si cambió)
            if (existingGroup.GroupTypeDefinitionId != request.GroupTypeDefinitionId)
            {
                var groupTypeDefinition = await _context.GroupTypeDefinitions
                    .FirstOrDefaultAsync(gt => gt.GroupTypeDefinitionId == request.GroupTypeDefinitionId &&
                                              (gt.TenantId == targetTenantId || gt.TenantId == null) &&
                                              gt.IsActive, cancellationToken);

                if (groupTypeDefinition == null)
                {
                    return UpdateGroupResult.Failure("El tipo de grupo especificado no existe o no está disponible");
                }
            }

            // 7.5. ✅ NUEVO: Validar director (requerido)
            Persona? directorPersona = null;
            if (existingGroup.DirectorPersonaId != request.DirectorPersonaId)
            {
                directorPersona = await _context.Personas
                    .FirstOrDefaultAsync(p => p.PersonaId == request.DirectorPersonaId &&
                                             p.TenantId == targetTenantId &&
                                             p.IsActive, cancellationToken);

                if (directorPersona == null)
                {
                    return UpdateGroupResult.Failure("El director especificado no existe o no pertenece a esta organización");
                }

                // Validar que la persona puede ser director
                var directorRoles = await _permissionService.GetUserActiveRolesAsync(request.DirectorPersonaId);
                if (!directorRoles.Contains("DIRECTOR") && !directorRoles.Contains("ADMIN") && !directorRoles.Contains("SUPER_ADMIN"))
                {
                    return UpdateGroupResult.Failure("La persona especificada no tiene permisos para dirigir grupos");
                }
            }
            else
            {
                // Si no cambió, usar el director actual
                directorPersona = existingGroup.Director;
            }

            // 8. Validar líder
            // Si el modo es SUPERVISOR_ASSISTED, el líder es obligatorio
            if (!string.IsNullOrEmpty(request.ModeKey) &&
                request.ModeKey.Equals("SUPERVISOR_ASSISTED", StringComparison.OrdinalIgnoreCase) &&
                !request.LeaderPersonaId.HasValue)
            {
                return UpdateGroupResult.Failure("El modo 'Asistido por Supervisor' requiere un líder asignado");
            }

            Persona? leaderUser = null;
            if (request.LeaderPersonaId.HasValue)
            {
                leaderUser = await _context.Personas
                    .FirstOrDefaultAsync(u => u.PersonaId == request.LeaderPersonaId.Value &&
                                             u.TenantId == targetTenantId &&
                                             u.IsActive, cancellationToken);

                if (leaderUser == null)
                {
                    return UpdateGroupResult.Failure("El líder especificado no existe o no pertenece a esta organización");
                }

                if (!await _permissionService.CanLeadGroupsAsync(request.LeaderPersonaId.Value))
                {
                    return UpdateGroupResult.Failure("El usuario especificado no tiene permisos para liderar grupos");
                }
            }

            // 9. Actualizar el grupo
            existingGroup.Name = request.Name.Trim();
            existingGroup.GroupTypeDefinitionId = request.GroupTypeDefinitionId;
            existingGroup.ParentGroupId = request.ParentGroupId;
            existingGroup.DirectorPersonaId = request.DirectorPersonaId;  // ← NUEVO
            existingGroup.LeaderPersonaId = request.LeaderPersonaId;
            existingGroup.ModeKey = validatedModeKey;               // ⭐ NUEVO
            existingGroup.IsActive = request.IsActive;

            await _context.SaveChangesAsync(cancellationToken);

            _logger.LogInformation("Group updated successfully: {GroupId} - {Name} - Mode: {ModeKey}",
                typeof(UpdateGroupCommandHandler), existingGroup.GroupId, existingGroup.Name, validatedModeKey ?? "null");

            // 10. Preparar respuesta
            var groupDetails = new GroupDetailsDto
            {
                GroupId = existingGroup.GroupId,
                TenantId = existingGroup.TenantId,
                Name = existingGroup.Name,
                GroupTypeDefinitionId = existingGroup.GroupTypeDefinitionId,
                ParentGroupId = existingGroup.ParentGroupId,
                ParentGroupName = parentGroup?.Name,
                DirectorPersonaId = existingGroup.DirectorPersonaId,                          // ← NUEVO
                DirectorFullName = $"{directorPersona!.FirstName} {directorPersona.LastName}".Trim(),  // ← NUEVO
                DirectorEmail = directorPersona?.Email ?? string.Empty,                        // ← NUEVO
                LeaderPersonaId = existingGroup.LeaderPersonaId,
                LeaderFullName = leaderUser != null ? $"{leaderUser.FirstName} {leaderUser.LastName}".Trim() : null,
                LeaderEmail = leaderUser?.Email,
                ModeKey = validatedModeKey,      // ⭐ NUEVO
                ModeName = modeName,             // ⭐ NUEVO
                IsActive = existingGroup.IsActive,
            };

            return UpdateGroupResult.Success(existingGroup.GroupId, groupDetails);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating group {GroupId}",
                typeof(UpdateGroupCommandHandler), request.GroupId);
            return UpdateGroupResult.Failure("Error interno del sistema al actualizar el grupo");
        }
    }

    private async Task<bool> WouldCreateCircularReference(Guid groupId, Guid parentGroupId, CancellationToken cancellationToken)
    {
        var currentParentId = parentGroupId;
        var visitedGroups = new HashSet<Guid> { groupId };
        var maxDepth = 10;
        var currentDepth = 0;

        while (currentParentId != Guid.Empty && currentDepth < maxDepth)
        {
            if (visitedGroups.Contains(currentParentId))
            {
                return true; // Circular reference detectada
            }

            visitedGroups.Add(currentParentId);

            var parentGroup = await _context.Groups
                .FirstOrDefaultAsync(g => g.GroupId == currentParentId, cancellationToken);

            if (parentGroup?.ParentGroupId == null)
            {
                break;
            }

            currentParentId = parentGroup.ParentGroupId.Value;
            currentDepth++;
        }

        return currentDepth >= maxDepth; // Demasiado profundo = posible circular
    }
}
