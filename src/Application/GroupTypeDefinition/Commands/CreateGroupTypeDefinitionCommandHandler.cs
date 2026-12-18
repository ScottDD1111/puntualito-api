using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Features.GroupTypes.Commands.CreateGroupTypeDefinition;
using MediatR;
using Microsoft.EntityFrameworkCore;

public class CreateGroupTypeDefinitionCommandHandler : IRequestHandler<CreateGroupTypeDefinitionCommand, CreateGroupTypeDefinitionResult>
{
    private readonly IApplicationDbContext _context;
    private readonly IUser _currentUserService;
    private readonly IAppLogger _logger;
    private readonly IRolePermissionService _permissionService;

    public CreateGroupTypeDefinitionCommandHandler(
        IApplicationDbContext context,
        IUser currentUserService,
        IAppLogger logger,
        IRolePermissionService permissionService)
    {
        _context = context;
        _currentUserService = currentUserService;
        _logger = logger;
        _permissionService = permissionService;
    }

    public async Task<CreateGroupTypeDefinitionResult> Handle(CreateGroupTypeDefinitionCommand request, CancellationToken cancellationToken)
    {
        try
        {
            var currentUserId = _currentUserService.PersonaId;
            if (string.IsNullOrEmpty(currentUserId))
                return CreateGroupTypeDefinitionResult.Failure("Usuario no autenticado");

            if (!Guid.TryParse(currentUserId, out var currentUserGuid))
                return CreateGroupTypeDefinitionResult.Failure("ID de usuario inválido");

            var currentUser = await _context.Personas
                .FirstOrDefaultAsync(u => u.PersonaId == currentUserGuid, cancellationToken);

            if (currentUser == null)
                return CreateGroupTypeDefinitionResult.Failure("Usuario actual no encontrado");

            // ✅ CAMBIO: Determinar TenantId y permisos usando el servicio
            Guid? targetTenantId;
            
            if (await _permissionService.HasRoleAsync(currentUserGuid, "SUPER_ADMIN"))
            {
                // SUPER_ADMIN puede crear tipos de sistema/global
                targetTenantId = null;
            }
            else if (currentUser.TenantId.HasValue &&
                     await _permissionService.HasAnyRoleAsync(currentUserGuid, "ADMIN", "TENANT_ADMIN"))
            {
                // ADMIN/TENANT_ADMIN pueden crear tipos para su tenant
                targetTenantId = currentUser.TenantId.Value;
            }
            else
            {
                return CreateGroupTypeDefinitionResult.Failure("No tiene permisos para crear tipos de grupo");
            }

            // Validar que no exista el TypeKey en este tenant/sistema
            var existingType = await _context.GroupTypeDefinitions
                .FirstOrDefaultAsync(gt => gt.TenantId == targetTenantId &&
                                           gt.TypeKey == request.TypeKey.ToUpperInvariant(),
                                      cancellationToken);

            if (existingType != null)
                return CreateGroupTypeDefinitionResult.Failure($"Ya existe un tipo de grupo con la clave '{request.TypeKey}' en este ámbito");

            // Crear GroupTypeDefinition
            var groupTypeDefinition = new GroupTypeDefinition
            {
                GroupTypeDefinitionId = Guid.NewGuid(),
                TenantId = targetTenantId,
                TypeKey = request.TypeKey.ToUpperInvariant(),
                DisplayName = request.DisplayName.Trim(),
                Description = request.Description?.Trim(),
                Color = request.Color ?? "#3B82F6",
                Icon = request.Icon ?? "users",
                IsSystemDefault = targetTenantId == null,
                IsActive = request.IsActive
            };

            _context.GroupTypeDefinitions.Add(groupTypeDefinition);
            await _context.SaveChangesAsync(cancellationToken);

            var dto = new GroupTypeDefinitionDto
            {
                GroupTypeDefinitionId = groupTypeDefinition.GroupTypeDefinitionId,
                TenantId = groupTypeDefinition.TenantId ?? Guid.Empty,
                TypeKey = groupTypeDefinition.TypeKey,
                DisplayName = groupTypeDefinition.DisplayName,
                Description = groupTypeDefinition.Description,
                Color = groupTypeDefinition.Color,
                Icon = groupTypeDefinition.Icon,
                IsSystemDefault = groupTypeDefinition.IsSystemDefault,
                IsActive = groupTypeDefinition.IsActive,
                CreatedAt = groupTypeDefinition.Created.DateTime,
                GroupCount = 0
            };

            return CreateGroupTypeDefinitionResult.Success(groupTypeDefinition.GroupTypeDefinitionId, dto);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating group type definition", typeof(CreateGroupTypeDefinitionCommandHandler));
            return CreateGroupTypeDefinitionResult.Failure("Error interno del sistema al crear el tipo de grupo");
        }
    }
}
