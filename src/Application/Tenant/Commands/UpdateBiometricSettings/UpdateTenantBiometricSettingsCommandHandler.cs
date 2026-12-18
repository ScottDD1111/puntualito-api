using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Tenants.Commands.UpdateBiometricSettings;

public class UpdateTenantBiometricSettingsCommandHandler : IRequestHandler<UpdateTenantBiometricSettingsCommand, UpdateTenantBiometricSettingsResult>
{
    private readonly IApplicationDbContext _context;
    private readonly IUser _currentUserService;
    private readonly IAppLogger _logger;
    private readonly IRolePermissionService _permissionService;

    public UpdateTenantBiometricSettingsCommandHandler(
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

    public async Task<UpdateTenantBiometricSettingsResult> Handle(UpdateTenantBiometricSettingsCommand request, CancellationToken cancellationToken)
    {
        try
        {
            _logger.LogInformation("Updating biometric settings for tenant {TenantId}", typeof(UpdateTenantBiometricSettingsCommandHandler), request.TenantId);

            // 1. Validar autenticación
            var currentUserId = _currentUserService.PersonaId;
            if (string.IsNullOrEmpty(currentUserId) || !Guid.TryParse(currentUserId, out var currentUserGuid))
            {
                return UpdateTenantBiometricSettingsResult.Failure("Usuario no autenticado");
            }

            var currentUser = await _context.Personas
                .Include(u => u.Tenant)
                .FirstOrDefaultAsync(u => u.PersonaId == currentUserGuid, cancellationToken);

            if (currentUser == null)
            {
                return UpdateTenantBiometricSettingsResult.Failure("Usuario actual no encontrado");
            }

            // 2. Validar permisos: Solo ADMIN y SUPER_ADMIN pueden modificar configuraciones
            var userRoles = await _permissionService.GetUserActiveRolesAsync(currentUserGuid);
            var canManageSettings = userRoles.Contains("ADMIN") || userRoles.Contains("SUPER_ADMIN");

            if (!canManageSettings)
            {
                return UpdateTenantBiometricSettingsResult.Failure("Solo administradores pueden modificar configuraciones del tenant");
            }

            // 3. Validar acceso al tenant
            if (currentUser.TenantId == null)
            {
                // SUPER_ADMIN: puede acceder a cualquier tenant, verificar que existe
                var targetTenant = await _context.Tenants
                    .FirstOrDefaultAsync(t => t.TenantId == request.TenantId && t.IsActive, cancellationToken);

                if (targetTenant == null)
                {
                    return UpdateTenantBiometricSettingsResult.Failure("El tenant especificado no existe o no está activo");
                }
            }
            else
            {
                // ADMIN: solo puede modificar su propio tenant
                if (currentUser.TenantId.Value != request.TenantId)
                {
                    return UpdateTenantBiometricSettingsResult.Failure("No tiene permisos para modificar las configuraciones de este tenant");
                }
            }

            // 4. Buscar configuraciones existentes
            var settings = await _context.TenantBiometricSettings
                .FirstOrDefaultAsync(s => s.TenantId == request.TenantId && !s.Archived, cancellationToken);

            if (settings == null)
            {
                return UpdateTenantBiometricSettingsResult.Failure("Configuraciones biométricas no encontradas para este tenant");
            }

            // 5. Actualizar configuraciones
            settings.FacialRecognitionThreshold = request.FacialRecognitionThreshold;
            settings.DeviceBiometricThreshold = request.DeviceBiometricThreshold;
            settings.PinFallbackEnabled = request.PinFallbackEnabled;
            settings.RequirePhotoEvidence = request.RequirePhotoEvidence;
            settings.AllowCustomThresholdsByPerson = request.AllowCustomThresholdsByPerson;
            settings.MinAllowedThreshold = request.MinAllowedThreshold;
            settings.MaxAllowedThreshold = request.MaxAllowedThreshold;
            settings.BiometricRetryLimit = request.BiometricRetryLimit;
            settings.UpdatedBy = currentUserGuid;

            // 6. Guardar cambios
            await _context.SaveChangesAsync(cancellationToken);

            _logger.LogInformation("Updated biometric settings for tenant {TenantId} by user {UserId}",
                typeof(UpdateTenantBiometricSettingsCommandHandler), request.TenantId, currentUserGuid);

            // 7. Retornar configuraciones actualizadas
            var updatedSettings = new TenantBiometricSettingsDto
            {
                FacialRecognitionThreshold = settings.FacialRecognitionThreshold,
                DeviceBiometricThreshold = settings.DeviceBiometricThreshold,
                PinFallbackEnabled = settings.PinFallbackEnabled,
                RequirePhotoEvidence = settings.RequirePhotoEvidence,
                AllowCustomThresholdsByPerson = settings.AllowCustomThresholdsByPerson,
                MinAllowedThreshold = settings.MinAllowedThreshold,
                MaxAllowedThreshold = settings.MaxAllowedThreshold,
                BiometricRetryLimit = settings.BiometricRetryLimit
            };

            return UpdateTenantBiometricSettingsResult.Success(updatedSettings);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating biometric settings for tenant {TenantId}", typeof(UpdateTenantBiometricSettingsCommandHandler), request.TenantId);
            return UpdateTenantBiometricSettingsResult.Failure("Error interno del sistema");
        }
    }
}
