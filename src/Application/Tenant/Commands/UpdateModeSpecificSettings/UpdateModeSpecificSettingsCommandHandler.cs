using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Tenants.Commands.UpdateModeSettings;

public class UpdateTenantModeSettingsCommandHandler : IRequestHandler<UpdateModeSpecificSettingsCommand, UpdateTenantModeSpecificSettingsResult>
{
    private readonly IApplicationDbContext _context;
    private readonly IUser _currentUserService;
    private readonly IAppLogger _logger;
    private readonly IRolePermissionService _permissionService;

    public UpdateTenantModeSettingsCommandHandler(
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

    public async Task<UpdateTenantModeSpecificSettingsResult> Handle(UpdateModeSpecificSettingsCommand request, CancellationToken cancellationToken)
    {
        try
        {
            _logger.LogInformation("Updating mode settings {ModeKey} for tenant {TenantId}", typeof(UpdateTenantModeSettingsCommandHandler), request.ModeKey, request.TenantId);

            // 1. Validar autenticación
            var currentUserId = _currentUserService.PersonaId;
            if (string.IsNullOrEmpty(currentUserId) || !Guid.TryParse(currentUserId, out var currentUserGuid))
            {
                return UpdateTenantModeSpecificSettingsResult.Failure("Usuario no autenticado");
            }

            var currentUser = await _context.Personas
                .Include(u => u.Tenant)
                .FirstOrDefaultAsync(u => u.PersonaId == currentUserGuid, cancellationToken);

            if (currentUser == null)
            {
                return UpdateTenantModeSpecificSettingsResult.Failure("Usuario actual no encontrado");
            }

            // 2. Validar permisos: Solo ADMIN y SUPER_ADMIN pueden modificar configuraciones
            var userRoles = await _permissionService.GetUserActiveRolesAsync(currentUserGuid);
            var canManageSettings = userRoles.Contains("ADMIN") || userRoles.Contains("SUPER_ADMIN");

            if (!canManageSettings)
            {
                return UpdateTenantModeSpecificSettingsResult.Failure("Solo administradores pueden modificar configuraciones del tenant");
            }

            // 3. Validar acceso al tenant
            if (currentUser.TenantId == null)
            {
                // SUPER_ADMIN: puede acceder a cualquier tenant
                var targetTenant = await _context.Tenants
                    .FirstOrDefaultAsync(t => t.TenantId == request.TenantId && t.IsActive, cancellationToken);

                if (targetTenant == null)
                {
                    return UpdateTenantModeSpecificSettingsResult.Failure("El tenant especificado no existe o no está activo");
                }
            }
            else
            {
                // ADMIN: solo puede modificar su propio tenant
                if (currentUser.TenantId.Value != request.TenantId)
                {
                    return UpdateTenantModeSpecificSettingsResult.Failure("No tiene permisos para modificar las configuraciones de este tenant");
                }
            }

            // 4. Validar que el modo existe y está habilitado para el tenant
            var mode = await _context.Modes
                .FirstOrDefaultAsync(m => m.ModeKey == request.ModeKey && m.IsActive, cancellationToken);

            if (mode == null)
            {
                return UpdateTenantModeSpecificSettingsResult.Failure($"El modo '{request.ModeKey}' no existe o no está activo");
            }

            // 5. Verificar que el tenant tiene este modo habilitado
            var tenantMode = await _context.TenantModes
                .FirstOrDefaultAsync(tm => tm.TenantId == request.TenantId && tm.ModeId == mode.ModeId && tm.IsEnabled, cancellationToken);

            if (tenantMode == null)
            {
                return UpdateTenantModeSpecificSettingsResult.Failure($"El modo '{request.ModeKey}' no está habilitado para este tenant");
            }

            // 6. Buscar configuraciones existentes del modo
            var modeSettings = await _context.TenantModeSettings
                .FirstOrDefaultAsync(tms => tms.TenantId == request.TenantId && tms.ModeId == mode.ModeId && !tms.Archived, cancellationToken);

            if (modeSettings == null)
            {
                return UpdateTenantModeSpecificSettingsResult.Failure($"Configuraciones del modo '{request.ModeKey}' no encontradas para este tenant");
            }

            // 7. Actualizar configuraciones
            modeSettings.MaxGroupSize = request.MaxGroupSize;
            modeSettings.AutoConfirmThreshold = request.AutoConfirmThreshold;
            modeSettings.OfflineCapabilityEnabled = request.OfflineCapabilityEnabled;
            modeSettings.SyncFrequencyMinutes = request.SyncFrequencyMinutes;
            modeSettings.EvidenceRetentionDays = request.EvidenceRetentionDays;
            modeSettings.CustomConfiguration = request.CustomConfiguration;

            // 8. Guardar cambios
            await _context.SaveChangesAsync(cancellationToken);

            _logger.LogInformation("Updated mode settings {ModeKey} for tenant {TenantId} by user {UserId}",
                typeof(UpdateTenantModeSettingsCommandHandler), request.ModeKey, request.TenantId, currentUserGuid);

            // 9. Retornar configuraciones actualizadas
            var updatedSetting = new TenantModeSettingDto
            {
                ModeKey = mode.ModeKey,
                ModeName = mode.Name,
                ModeDescription = mode.Description,
                IsEnabled = tenantMode.IsEnabled,
                Priority = tenantMode.Priority,
                MaxGroupSize = modeSettings.MaxGroupSize,
                AutoConfirmThreshold = modeSettings.AutoConfirmThreshold,
                OfflineCapabilityEnabled = modeSettings.OfflineCapabilityEnabled,
                SyncFrequencyMinutes = modeSettings.SyncFrequencyMinutes,
                EvidenceRetentionDays = modeSettings.EvidenceRetentionDays,
                CustomConfiguration = modeSettings.CustomConfiguration
            };

            return UpdateTenantModeSpecificSettingsResult.Success(updatedSetting);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating mode settings {ModeKey} for tenant {TenantId}", typeof(UpdateTenantModeSettingsCommandHandler), request.ModeKey, request.TenantId);
            return UpdateTenantModeSpecificSettingsResult.Failure("Error interno del sistema");
        }
    }
}
