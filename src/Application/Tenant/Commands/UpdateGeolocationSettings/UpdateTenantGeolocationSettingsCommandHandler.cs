using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Tenants.Commands.UpdateGeolocationSettings;

public class UpdateTenantGeolocationSettingsCommandHandler : IRequestHandler<UpdateTenantGeolocationSettingsCommand, UpdateTenantGeolocationSettingsResult>
{
    private readonly IApplicationDbContext _context;
    private readonly IUser _currentUserService;
    private readonly IAppLogger _logger;
    private readonly IRolePermissionService _permissionService;

    public UpdateTenantGeolocationSettingsCommandHandler(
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

    public async Task<UpdateTenantGeolocationSettingsResult> Handle(UpdateTenantGeolocationSettingsCommand request, CancellationToken cancellationToken)
    {
        try
        {
            _logger.LogInformation("Updating geolocation settings for tenant {TenantId}", typeof(UpdateTenantGeolocationSettingsCommandHandler), request.TenantId);

            // 1. Validar autenticación
            var currentUserId = _currentUserService.PersonaId;
            if (string.IsNullOrEmpty(currentUserId) || !Guid.TryParse(currentUserId, out var currentUserGuid))
            {
                return UpdateTenantGeolocationSettingsResult.Failure("Usuario no autenticado");
            }

            var currentUser = await _context.Personas
                .Include(u => u.Tenant)
                .FirstOrDefaultAsync(u => u.PersonaId == currentUserGuid, cancellationToken);

            if (currentUser == null)
            {
                return UpdateTenantGeolocationSettingsResult.Failure("Usuario actual no encontrado");
            }

            // 2. Validar permisos: Solo ADMIN y SUPER_ADMIN pueden modificar configuraciones
            var userRoles = await _permissionService.GetUserActiveRolesAsync(currentUserGuid);
            var canManageSettings = userRoles.Contains("ADMIN") || userRoles.Contains("SUPER_ADMIN");

            if (!canManageSettings)
            {
                return UpdateTenantGeolocationSettingsResult.Failure("Solo administradores pueden modificar configuraciones del tenant");
            }

            // 3. Validar acceso al tenant
            if (currentUser.TenantId == null)
            {
                // SUPER_ADMIN: puede acceder a cualquier tenant, verificar que existe
                var targetTenant = await _context.Tenants
                    .FirstOrDefaultAsync(t => t.TenantId == request.TenantId && t.IsActive, cancellationToken);

                if (targetTenant == null)
                {
                    return UpdateTenantGeolocationSettingsResult.Failure("El tenant especificado no existe o no está activo");
                }
            }
            else
            {
                // ADMIN: solo puede modificar su propio tenant
                if (currentUser.TenantId.Value != request.TenantId)
                {
                    return UpdateTenantGeolocationSettingsResult.Failure("No tiene permisos para modificar las configuraciones de este tenant");
                }
            }

            // 4. Buscar configuraciones existentes
            var settings = await _context.TenantGeolocationSettings
                .FirstOrDefaultAsync(s => s.TenantId == request.TenantId && !s.Archived, cancellationToken);

            if (settings == null)
            {
                return UpdateTenantGeolocationSettingsResult.Failure("Configuraciones de geolocalización no encontradas para este tenant");
            }

            // 5. Actualizar configuraciones (simplificado)
            settings.DefaultRadiusMeters = request.DefaultRadiusMeters;
            settings.ValidationMode = request.ValidationMode; // Mapea automáticamente a StrictValidation y RequireGeoValidation
            settings.AllowCustomRadiusByGroup = request.AllowCustomRadiusByGroup;
            settings.GeoAccuracyThreshold = request.GeoAccuracyThreshold;
            settings.UpdatedBy = currentUserGuid;

            // 6. Guardar cambios
            await _context.SaveChangesAsync(cancellationToken);

            _logger.LogInformation("Updated geolocation settings for tenant {TenantId} by user {UserId}",
                typeof(UpdateTenantGeolocationSettingsCommandHandler), request.TenantId, currentUserGuid);

            // 7. Retornar configuraciones actualizadas (simplificado)
            var updatedSettings = new TenantGeolocationSettingsDto
            {
                DefaultRadiusMeters = settings.DefaultRadiusMeters,
                ValidationMode = settings.ValidationMode,
                AllowCustomRadiusByGroup = settings.AllowCustomRadiusByGroup
            };

            return UpdateTenantGeolocationSettingsResult.Success(updatedSettings);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating geolocation settings for tenant {TenantId}", typeof(UpdateTenantGeolocationSettingsCommandHandler), request.TenantId);
            return UpdateTenantGeolocationSettingsResult.Failure("Error interno del sistema");
        }
    }
}
