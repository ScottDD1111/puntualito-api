using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Application.Features.Groups.Commands.CreateGroup;

public class CreateGroupCommandHandler : IRequestHandler<CreateGroupCommand, CreateGroupResult>
{
    private readonly IApplicationDbContext _context;
    private readonly IUser _currentUserService;
    private readonly IAppLogger _logger;
    private readonly IRolePermissionService _permissionService;
    private readonly IGroupModeService _groupModeService;  

    public CreateGroupCommandHandler(
        IApplicationDbContext context,
        IUser currentUserService,
        IAppLogger logger,
        IRolePermissionService permissionService,
        IGroupModeService groupModeService)  
    {
        _context = context;
        _currentUserService = currentUserService;
        _logger = logger;
        _permissionService = permissionService;
        _groupModeService = groupModeService;  
    }

    public async Task<CreateGroupResult> Handle(CreateGroupCommand request, CancellationToken cancellationToken)
    {
        try
        {
            _logger.LogInformation("Creating group with name {Name}", typeof(CreateGroupCommandHandler), request.Name);

            // 1. Validar autenticación
            var currentUserId = _currentUserService.PersonaId;
            if (string.IsNullOrEmpty(currentUserId) || !Guid.TryParse(currentUserId, out var currentUserGuid))
            {
                return CreateGroupResult.Failure("Usuario no autenticado");
            }

            var currentUser = await _context.Personas
                .Include(u => u.Tenant)
                .FirstOrDefaultAsync(u => u.PersonaId == currentUserGuid, cancellationToken);

            if (currentUser == null)
            {
                return CreateGroupResult.Failure("Usuario actual no encontrado");
            }

            // 2. Validar permisos: Solo ADMIN y SUPER_ADMIN pueden crear grupos
            var userRoles = await _permissionService.GetUserActiveRolesAsync(currentUserGuid);
            var canCreateGroups = userRoles.Contains("ADMIN") || userRoles.Contains("SUPER_ADMIN");

            if (!canCreateGroups)
            {
                return CreateGroupResult.Failure("Solo administradores pueden crear grupos");
            }

            // 3. Determinar tenant destino
            Guid targetTenantId;
            if (currentUser.TenantId == null)
            {
                // SUPER_ADMIN debe especificar tenant
                if (!request.TenantId.HasValue)
                {
                    return CreateGroupResult.Failure("Debe especificar un TenantId para crear grupos como usuario global");
                }

                var targetTenant = await _context.Tenants
                    .FirstOrDefaultAsync(t => t.TenantId == request.TenantId.Value && t.IsActive, cancellationToken);

                if (targetTenant == null)
                {
                    return CreateGroupResult.Failure("El tenant especificado no existe o no está activo");
                }

                targetTenantId = request.TenantId.Value;
            }
            else
            {
                // ADMIN usa su tenant
                targetTenantId = currentUser.TenantId.Value;
            }

            // ⭐ 3.5. Validar ModeKey (si se especifica)
            string? validatedModeKey = null;
            string? modeName = null;

            if (!string.IsNullOrEmpty(request.ModeKey))
            {
                var isModeValid = await _groupModeService.ValidateGroupModeAsync(targetTenantId, request.ModeKey, cancellationToken);
                if (!isModeValid)
                {
                    return CreateGroupResult.Failure($"El modo '{request.ModeKey}' no está habilitado para esta organización");
                }

                validatedModeKey = request.ModeKey;

                // Obtener nombre del modo para la respuesta
                var mode = await _context.Modes
                    .FirstOrDefaultAsync(m => m.ModeKey == request.ModeKey, cancellationToken);
                modeName = mode?.Name;
            }

            // 4. Validar que el nombre no existe en el tenant
            var existingGroup = await _context.Groups
                .FirstOrDefaultAsync(g => g.TenantId == targetTenantId &&
                                         g.Name.ToLower() == request.Name.ToLower(),
                                   cancellationToken);

            if (existingGroup != null)
            {
                return CreateGroupResult.Failure($"Ya existe un grupo con el nombre '{request.Name}' en esta organización");
            }

            // 5. Validar grupo padre (si se especifica)
            Group? parentGroup = null;
            if (request.ParentGroupId.HasValue)
            {
                parentGroup = await _context.Groups
                    .FirstOrDefaultAsync(g => g.GroupId == request.ParentGroupId.Value &&
                                             g.TenantId == targetTenantId &&
                                             g.IsActive, cancellationToken);

                if (parentGroup == null)
                {
                    return CreateGroupResult.Failure("El grupo padre especificado no existe o no pertenece a esta organización");
                }
            }

            // 6. Validar GroupTypeDefinition
            var groupTypeDefinition = await _context.GroupTypeDefinitions
                .FirstOrDefaultAsync(gt => gt.GroupTypeDefinitionId == request.GroupTypeDefinitionId &&
                                          (gt.TenantId == targetTenantId || gt.TenantId == null) &&
                                          gt.IsActive, cancellationToken);

            if (groupTypeDefinition == null)
            {
                return CreateGroupResult.Failure("El tipo de grupo especificado no existe o no está disponible");
            }

            // 7. Validar director (requerido)
            var directorUser = await _context.Personas
                .FirstOrDefaultAsync(u => u.PersonaId == request.DirectorPersonaId &&
                                         u.TenantId == targetTenantId &&
                                         u.IsActive, cancellationToken);

            if (directorUser == null)
            {
                return CreateGroupResult.Failure("El director especificado no existe o no pertenece a esta organización");
            }

            // Validar que el usuario puede ser director (opcional, dependiendo de tu lógica de negocio)
            var directorRoles = await _permissionService.GetUserActiveRolesAsync(request.DirectorPersonaId);
            if (!directorRoles.Contains("DIRECTOR") && !directorRoles.Contains("ADMIN") && !directorRoles.Contains("SUPER_ADMIN"))
            {
                return CreateGroupResult.Failure("El usuario especificado no tiene permisos para dirigir grupos");
            }

            // 8. Validar líder (si se especifica)
            Persona? leaderUser = null;
            if (request.LeaderPersonaId.HasValue)
            {
                leaderUser = await _context.Personas
                    .FirstOrDefaultAsync(u => u.PersonaId == request.LeaderPersonaId.Value &&
                                             u.TenantId == targetTenantId &&
                                             u.IsActive, cancellationToken);

                if (leaderUser == null)
                {
                    return CreateGroupResult.Failure("El líder especificado no existe o no pertenece a esta organización");
                }

                if (!await _permissionService.CanLeadGroupsAsync(request.LeaderPersonaId.Value))
                {
                    return CreateGroupResult.Failure("El usuario especificado no tiene permisos para liderar grupos");
                }
            }

            // 9. Crear el grupo
            var newGroup = new Group
            {
                GroupId = Guid.NewGuid(),
                TenantId = targetTenantId,
                Name = request.Name.Trim(),
                GroupTypeDefinitionId = request.GroupTypeDefinitionId,
                ParentGroupId = request.ParentGroupId,
                DirectorPersonaId = request.DirectorPersonaId,
                LeaderPersonaId = request.LeaderPersonaId,
                ModeKey = validatedModeKey,
                IsActive = request.IsActive
            };

            _context.Groups.Add(newGroup);

            // 10. Guardar cambios
            await _context.SaveChangesAsync(cancellationToken);

            _logger.LogInformation("Group created successfully: {GroupId} - {Name} - Mode: {ModeKey}",
                typeof(CreateGroupCommandHandler), newGroup.GroupId, newGroup.Name, validatedModeKey ?? "null");

            // 11. Preparar respuesta
            var groupDetails = new GroupDetailsDto
            {
                GroupId = newGroup.GroupId,
                TenantId = newGroup.TenantId,
                Name = newGroup.Name,
                GroupTypeDefinitionId = newGroup.GroupTypeDefinitionId,
                ParentGroupId = newGroup.ParentGroupId,
                ParentGroupName = parentGroup?.Name,
                DirectorPersonaId = newGroup.DirectorPersonaId,
                DirectorFullName = $"{directorUser.FirstName} {directorUser.LastName}".Trim(),
                DirectorEmail = directorUser.Email ?? string.Empty,
                LeaderPersonaId = newGroup.LeaderPersonaId,
                LeaderFullName = leaderUser != null ? $"{leaderUser.FirstName} {leaderUser.LastName}".Trim() : null,
                LeaderEmail = leaderUser?.Email,
                ModeKey = validatedModeKey,      
                ModeName = modeName,             
                IsActive = newGroup.IsActive,
                PersonCount = 0,
                CreatedAt = DateTime.UtcNow
            };

            return CreateGroupResult.Success(newGroup.GroupId, groupDetails);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating group with name {Name}",
                typeof(CreateGroupCommandHandler), request.Name);
            return CreateGroupResult.Failure("Error interno del sistema al crear el grupo");
        }
    }
}
