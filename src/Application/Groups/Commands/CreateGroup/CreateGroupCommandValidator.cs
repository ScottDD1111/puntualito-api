using FluentValidation;
using CleanArchitecture.Application.Common.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Application.Features.Groups.Commands.CreateGroup;

public class CreateGroupCommandValidator : AbstractValidator<CreateGroupCommand>
{
    private readonly IApplicationDbContext _context;
    private readonly IUser _currentUserService;
    private readonly IRolePermissionService _permissionService;

    public CreateGroupCommandValidator(
        IApplicationDbContext context, 
        IUser currentUserService,
        IRolePermissionService permissionService)
    {
        _context = context;
        _currentUserService = currentUserService;
        _permissionService = permissionService;

        RuleFor(x => x.Name)
            .NotEmpty()
            .WithMessage("El nombre del grupo es requerido")
            .MaximumLength(200)
            .WithMessage("El nombre del grupo no puede exceder 200 caracteres")
            .Matches(@"^[a-zA-ZÀ-ÿñÑ0-9\s\-_\.]+$")
            .WithMessage("El nombre del grupo solo puede contener letras, números, espacios y algunos símbolos (-, _, .)")
            .MustAsync(BeUniqueGroupName)
            .WithMessage("Ya existe un grupo con este nombre en su organización");

        RuleFor(x => x.GroupTypeDefinitionId)
            .NotEmpty()
            .WithMessage("El tipo de grupo es requerido")
            .MustAsync(BeValidGroupTypeDefinition)
            .WithMessage("El tipo de grupo especificado no existe o no está disponible para su organización");

        RuleFor(x => x.ParentGroupId)
            .MustAsync(BeValidParentGroup)
            .WithMessage("El grupo padre especificado no existe o no pertenece a su organización")
            .MustAsync(NotCreateCircularReference)
            .WithMessage("No se puede crear una referencia circular en la jerarquía de grupos")
            .When(x => x.ParentGroupId.HasValue);

        RuleFor(x => x.LeaderPersonaId)
            .MustAsync(BeValidLeader)
            .WithMessage("El líder especificado no existe, no está activo, o no tiene permisos para liderar grupos")
            .When(x => x.LeaderPersonaId.HasValue);

        // Validación condicional: si el tenant tiene modos que requieren leader
        RuleFor(x => x)
            .MustAsync(ValidateLeaderRequirement)
            .WithMessage("Este grupo requiere un líder según la configuración de su organización")
            .WithName("LeaderPersonaId");
    }

    private async Task<bool> BeValidGroupTypeDefinition(CreateGroupCommand command, Guid groupTypeDefinitionId, CancellationToken cancellationToken)
    {
        var currentUserId = _currentUserService.PersonaId;
        if (string.IsNullOrEmpty(currentUserId))
            return false;

        var currentUser = await _context.Personas
            .FirstOrDefaultAsync(u => u.PersonaId.ToString() == currentUserId, cancellationToken);

        if (currentUser == null)
            return false;

        // Determinar el tenant correcto
        Guid? targetTenantId = currentUser.TenantId;
        
        // Si es SUPER_ADMIN (TenantId = null), usar el tenant del comando
        if (currentUser.TenantId == null && command.TenantId.HasValue)
        {
            targetTenantId = command.TenantId.Value;
        }

        // Permitir tipos del sistema (TenantId = null) y tipos del tenant objetivo
        var groupTypeDefinition = await _context.GroupTypeDefinitions
            .FirstOrDefaultAsync(gt => gt.GroupTypeDefinitionId == groupTypeDefinitionId &&
                                      (gt.TenantId == targetTenantId || gt.TenantId == null) &&
                                      gt.IsActive, cancellationToken);

        return groupTypeDefinition != null;
    }

    private async Task<bool> BeUniqueGroupName(CreateGroupCommand command, string name, CancellationToken cancellationToken)
    {
        var currentUserId = _currentUserService.PersonaId;
        if (string.IsNullOrEmpty(currentUserId))
            return false;

        var currentUser = await _context.Personas
            .FirstOrDefaultAsync(u => u.PersonaId.ToString() == currentUserId, cancellationToken);

        if (currentUser == null)
            return false;

        // Determinar el tenant correcto
        Guid? targetTenantId = currentUser.TenantId;
        
        // Si es SUPER_ADMIN (TenantId = null), usar el tenant del comando
        if (currentUser.TenantId == null && command.TenantId.HasValue)
        {
            targetTenantId = command.TenantId.Value;
        }

        // Validar unicidad en el tenant objetivo
        var existingGroup = await _context.Groups
            .FirstOrDefaultAsync(g => g.TenantId == targetTenantId &&
                                     g.Name.ToLower() == name.ToLower(), cancellationToken);

        return existingGroup == null;
    }

    private async Task<bool> BeValidParentGroup(CreateGroupCommand command, Guid? parentGroupId, CancellationToken cancellationToken)
    {
        if (!parentGroupId.HasValue) return true;

        var currentUserId = _currentUserService.PersonaId;
        if (string.IsNullOrEmpty(currentUserId))
            return false;

        var currentUser = await _context.Personas
            .FirstOrDefaultAsync(u => u.PersonaId.ToString() == currentUserId, cancellationToken);

        if (currentUser == null)
            return false;

        // Determinar el tenant correcto
        Guid? targetTenantId = currentUser.TenantId;
        
        // Si es SUPER_ADMIN (TenantId = null), usar el tenant del comando
        if (currentUser.TenantId == null && command.TenantId.HasValue)
        {
            targetTenantId = command.TenantId.Value;
        }

        var parentGroup = await _context.Groups
            .FirstOrDefaultAsync(g => g.GroupId == parentGroupId.Value &&
                                     g.IsActive &&
                                     g.TenantId == targetTenantId, cancellationToken);

        return parentGroup != null;
    }

    private async Task<bool> NotCreateCircularReference(CreateGroupCommand command, Guid? parentGroupId, CancellationToken cancellationToken)
    {
        if (!parentGroupId.HasValue) return true;

        var currentUserId = _currentUserService.PersonaId;
        if (string.IsNullOrEmpty(currentUserId))
            return false;

        var currentUser = await _context.Personas
            .FirstOrDefaultAsync(u => u.PersonaId.ToString() == currentUserId, cancellationToken);

        if (currentUser == null)
            return false;

        // Determinar el tenant correcto
        Guid? targetTenantId = currentUser.TenantId;
        
        // Si es SUPER_ADMIN (TenantId = null), usar el tenant del comando
        if (currentUser.TenantId == null && command.TenantId.HasValue)
        {
            targetTenantId = command.TenantId.Value;
        }

        var currentParentId = parentGroupId.Value;
        var visitedGroups = new HashSet<Guid>();
        var maxDepth = 10;
        var currentDepth = 0;

        while (currentParentId != Guid.Empty && currentDepth < maxDepth)
        {
            if (visitedGroups.Contains(currentParentId))
            {
                return false;
            }

            visitedGroups.Add(currentParentId);

            var parentGroup = await _context.Groups
                .FirstOrDefaultAsync(g => g.GroupId == currentParentId &&
                                         g.TenantId == targetTenantId, cancellationToken);

            if (parentGroup?.ParentGroupId == null)
            {
                break;
            }

            currentParentId = parentGroup.ParentGroupId.Value;
            currentDepth++;
        }

        if (currentDepth >= maxDepth)
        {
            return false;
        }

        return true;
    }

    private async Task<bool> BeValidLeader(CreateGroupCommand command, Guid? leaderUserId, CancellationToken cancellationToken)
    {
        if (!leaderUserId.HasValue) return true;

        var currentUserId = _currentUserService.PersonaId;
        if (string.IsNullOrEmpty(currentUserId))
            return false;

        var currentUser = await _context.Personas
            .FirstOrDefaultAsync(u => u.PersonaId.ToString() == currentUserId, cancellationToken);

        if (currentUser == null)
            return false;

        // Determinar el tenant correcto
        Guid? targetTenantId = currentUser.TenantId;
        
        // Si es SUPER_ADMIN (TenantId = null), usar el tenant del comando
        if (currentUser.TenantId == null && command.TenantId.HasValue)
        {
            targetTenantId = command.TenantId.Value;
        }

        var leader = await _context.Personas
            .FirstOrDefaultAsync(u => u.PersonaId == leaderUserId.Value &&
                                     u.IsActive &&
                                     u.TenantId == targetTenantId, cancellationToken);

        if (leader == null)
            return false;

        // Usar el servicio de permisos en lugar de acceso directo a Role
        if (!await _permissionService.CanLeadGroupsAsync(leaderUserId.Value))
            return false;

        if (!leader.IsActive)
            return false;

        // Validar límite de grupos por líder
        var leaderGroupCount = await _context.Groups
            .CountAsync(g => g.LeaderPersonaId == leaderUserId.Value &&
                            g.IsActive &&
                            g.TenantId == targetTenantId, cancellationToken);

        const int maxGroupsPerLeader = 10;
        if (leaderGroupCount >= maxGroupsPerLeader)
            return false;

        return true;
    }

    private async Task<bool> ValidateLeaderRequirement(CreateGroupCommand command, CancellationToken cancellationToken)
    {
        var currentUserId = _currentUserService.PersonaId;
        if (string.IsNullOrEmpty(currentUserId))
            return false;

        if (!Guid.TryParse(currentUserId, out var currentUserGuid))
            return false;

        var currentUser = await _context.Personas
            .FirstOrDefaultAsync(u => u.PersonaId == currentUserGuid, cancellationToken);

        if (currentUser == null)
            return false;

        // Determinar el tenant correcto
        Guid? targetTenantId = currentUser.TenantId;
        
        // Si es SUPER_ADMIN (TenantId = null), usar el tenant del comando
        if (currentUser.TenantId == null && command.TenantId.HasValue)
        {
            targetTenantId = command.TenantId.Value;
        }

        // Permitir tipos del sistema (TenantId = null) y tipos del tenant objetivo
        var groupTypeDefinition = await _context.GroupTypeDefinitions
            .FirstOrDefaultAsync(gt => gt.GroupTypeDefinitionId == command.GroupTypeDefinitionId &&
                                      (gt.TenantId == targetTenantId || gt.TenantId == null), 
                                      cancellationToken);

        if (groupTypeDefinition == null)
            return false;

        // Si el modo del grupo es SUPERVISOR_ASSISTED, el líder es obligatorio
        if (!string.IsNullOrEmpty(command.ModeKey) &&
            command.ModeKey.Equals("SUPERVISOR_ASSISTED", StringComparison.OrdinalIgnoreCase))
        {
            if (!command.LeaderPersonaId.HasValue)
                return false;
        }

        // Solo verificar configuraciones de tenant si tenemos un tenant válido
        if (!targetTenantId.HasValue)
            return true;

        // Si no se especifica ModeKey, verificar si el tenant solo tiene SUPERVISOR_ASSISTED
        if (string.IsNullOrEmpty(command.ModeKey))
        {
            var tenantModes = await _context.TenantModes
                .Include(tm => tm.Mode)
                .Where(tm => tm.TenantId == targetTenantId.Value && tm.IsEnabled)
                .Select(tm => tm.Mode.ModeKey)
                .ToListAsync(cancellationToken);

            // Si el único modo habilitado es SUPERVISOR_ASSISTED, el líder es obligatorio
            if (tenantModes.Count == 1 && tenantModes.Contains("SUPERVISOR_ASSISTED"))
            {
                if (!command.LeaderPersonaId.HasValue)
                    return false;
            }

            // Si SUPERVISOR_ASSISTED es el modo primario (Priority = 1), el líder es obligatorio
            var primaryMode = await _context.TenantModes
                .Include(tm => tm.Mode)
                .Where(tm => tm.TenantId == targetTenantId.Value && tm.IsEnabled)
                .OrderBy(tm => tm.Priority)
                .FirstOrDefaultAsync(cancellationToken);

            if (primaryMode?.Mode.ModeKey == "SUPERVISOR_ASSISTED" && !command.LeaderPersonaId.HasValue)
                return false;
        }

        var tenant = await _context.Tenants
            .FirstOrDefaultAsync(t => t.TenantId == targetTenantId.Value, cancellationToken);

        if (tenant == null)
            return false;

        var supervisedModes = await _context.TenantModeSettings
            .Where(tms => tms.TenantId == targetTenantId.Value)
            .AnyAsync(cancellationToken);

        if (supervisedModes)
        {
            var requiresLeaderGroupTypes = new[] { "FLEET", "SHIFT", "BRIGADE" };

            if (requiresLeaderGroupTypes.Contains(groupTypeDefinition.TypeKey))
            {
                if (!command.LeaderPersonaId.HasValue)
                    return false;
            }
        }

        // Validar según la industria del tenant
        if (tenant.Industry == Domain.Enums.IndustryType.Construction ||
            tenant.Industry == Domain.Enums.IndustryType.Manufacturing)
        {
            if (groupTypeDefinition.TypeKey is "TEAM" or "FLEET")
            {
                if (!command.LeaderPersonaId.HasValue)
                    return false;
            }
        }

        if (groupTypeDefinition.TypeKey == "SHIFT")
        {
            if (!command.LeaderPersonaId.HasValue)
                return false;
        }

        var tenantUserCount = await _context.Personas
            .CountAsync(u => u.TenantId == targetTenantId.Value && u.IsActive, cancellationToken);

        if (tenantUserCount > 100)
        {
            if (groupTypeDefinition.TypeKey is "DEPARTMENT" or "TEAM")
            {
                if (!command.LeaderPersonaId.HasValue)
                    return false;
            }
        }

        // Usar el servicio para verificar rol LEADER
        if (await _permissionService.IsLeaderRoleAsync(currentUserGuid))
        {
            if (!command.ParentGroupId.HasValue && !command.LeaderPersonaId.HasValue)
                return false;
        }

        return true;
    }
}
