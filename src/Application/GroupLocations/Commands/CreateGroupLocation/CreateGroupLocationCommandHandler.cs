using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Application.GroupLocations.Commands.CreateGroupLocation;

public class CreateGroupLocationCommandHandler : IRequestHandler<CreateGroupLocationCommand, CreateGroupLocationResult>
{
    private readonly IApplicationDbContext _context;
    private readonly IUser _currentUserService;
    private readonly IAppLogger _logger;
    private readonly IRolePermissionService _permissionService;

    public CreateGroupLocationCommandHandler(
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

    public async Task<CreateGroupLocationResult> Handle(CreateGroupLocationCommand request, CancellationToken cancellationToken)
    {
        try
        {
            _logger.LogInformation("Creating location for group {GroupId}", typeof(CreateGroupLocationCommandHandler), request.GroupId);

            // 1. Validar autenticación
            var currentUserId = _currentUserService.PersonaId;
            if (string.IsNullOrEmpty(currentUserId) || !Guid.TryParse(currentUserId, out var currentUserGuid))
            {
                return CreateGroupLocationResult.Failure("Usuario no autenticado");
            }

            var currentUser = await _context.Personas
                .Include(u => u.Tenant)
                .FirstOrDefaultAsync(u => u.PersonaId == currentUserGuid, cancellationToken);

            if (currentUser == null)
            {
                return CreateGroupLocationResult.Failure("Usuario actual no encontrado");
            }

            // 2. Validar permisos: ADMIN, SUPER_ADMIN o DIRECTOR del grupo
            var userRoles = await _permissionService.GetUserActiveRolesAsync(currentUserGuid);
            var isAdmin = userRoles.Contains("ADMIN") || userRoles.Contains("SUPER_ADMIN");

            // 3. Obtener el grupo
            var group = await _context.Groups
                .FirstOrDefaultAsync(g => g.GroupId == request.GroupId, cancellationToken);

            if (group == null)
            {
                return CreateGroupLocationResult.Failure("El grupo especificado no existe");
            }

            // Validar que el usuario tenga acceso al grupo
            var isDirectorOfGroup = group.DirectorPersonaId == currentUserGuid;

            if (!isAdmin && !isDirectorOfGroup)
            {
                return CreateGroupLocationResult.Failure("No tiene permisos para agregar ubicaciones a este grupo");
            }

            // Validar tenant (si el usuario tiene tenant asignado)
            if (currentUser.TenantId.HasValue && group.TenantId != currentUser.TenantId.Value)
            {
                return CreateGroupLocationResult.Failure("No tiene permisos para modificar grupos de otra organización");
            }

            // 4. Validar que no exista otra ubicación con el mismo nombre en el grupo
            var existingLocation = await _context.GroupLocations
                .FirstOrDefaultAsync(l => l.GroupId == request.GroupId &&
                                         l.Name.ToLower() == request.Name.ToLower(),
                                    cancellationToken);

            if (existingLocation != null)
            {
                return CreateGroupLocationResult.Failure($"Ya existe una ubicación con el nombre '{request.Name}' en este grupo");
            }

            // 5. Si es default, desmarcar otras ubicaciones default del grupo
            if (request.IsDefault)
            {
                var existingDefaults = await _context.GroupLocations
                    .Where(l => l.GroupId == request.GroupId && l.IsDefault)
                    .ToListAsync(cancellationToken);

                foreach (var loc in existingDefaults)
                {
                    loc.IsDefault = false;
                }
            }

            // 6. Crear la ubicación
            var newLocation = new GroupLocation
            {
                LocationId = Guid.NewGuid(),
                TenantId = group.TenantId,
                GroupId = request.GroupId,
                Name = request.Name.Trim(),
                Description = request.Description?.Trim(),
                Latitude = request.Latitude,
                Longitude = request.Longitude,
                RadiusMeters = request.RadiusMeters > 0 ? request.RadiusMeters : 100,
                IsActive = request.IsActive,
                IsDefault = request.IsDefault
            };

            _context.GroupLocations.Add(newLocation);
            await _context.SaveChangesAsync(cancellationToken);

            _logger.LogInformation("Location created successfully: {LocationId} for group {GroupId}",
                typeof(CreateGroupLocationCommandHandler), newLocation.LocationId, request.GroupId);

            return CreateGroupLocationResult.Success(newLocation.LocationId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating location for group {GroupId}",
                typeof(CreateGroupLocationCommandHandler), request.GroupId);
            return CreateGroupLocationResult.Failure("Error interno del sistema al crear la ubicación");
        }
    }
}
