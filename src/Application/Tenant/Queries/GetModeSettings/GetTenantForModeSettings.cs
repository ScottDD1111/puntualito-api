using CleanArchitecture.Application.Common.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Application.Tenants.Queries.GetModeSettings;

// Query para obtener TODOS los modos configurados del tenant
public record GetTenantModeSettingsQuery(Guid TenantId) : IRequest<GetTenantModeSettingsResult>;

// Query para obtener configuraciones de un modo específico
public record GetTenantModeSettingQuery(Guid TenantId, string ModeKey) : IRequest<GetTenantModeSettingResult>;

public class GetTenantModeSettingsQueryHandler : IRequestHandler<GetTenantModeSettingsQuery, GetTenantModeSettingsResult>
{
    private readonly IApplicationDbContext _context;
    private readonly IUser _currentUserService;
    private readonly IAppLogger _logger;
    private readonly IRolePermissionService _permissionService;

    public GetTenantModeSettingsQueryHandler(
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

    public async Task<GetTenantModeSettingsResult> Handle(GetTenantModeSettingsQuery request, CancellationToken cancellationToken)
    {
        try
        {
            _logger.LogInformation("Getting mode settings for tenant {TenantId}", typeof(GetTenantModeSettingsQueryHandler), request.TenantId);

            // 1. Validar autenticación y permisos
            var permissionResult = await ValidatePermissionsAsync(request.TenantId, cancellationToken);
            if (!permissionResult.IsValid)
            {
                return GetTenantModeSettingsResult.Failure(permissionResult.ErrorMessage);
            }

            // 2. Obtener todos los modos configurados del tenant usando JOIN manual
            var modeSettings = await (from tms in _context.TenantModeSettings
                                      join tm in _context.TenantModes on new { tms.TenantId, tms.ModeId } equals new { tm.TenantId, tm.ModeId }
                                      join m in _context.Modes on tms.ModeId equals m.ModeId
                                      where tms.TenantId == request.TenantId && !tms.Archived && tm.IsEnabled
                                      select new TenantModeSettingDto
                                      {
                                          ModeKey = m.ModeKey,
                                          ModeName = m.Name,
                                          ModeDescription = m.Description,
                                          IsEnabled = tm.IsEnabled,
                                          Priority = tm.Priority,
                                          MaxGroupSize = tms.MaxGroupSize,
                                          AutoConfirmThreshold = tms.AutoConfirmThreshold,
                                          OfflineCapabilityEnabled = tms.OfflineCapabilityEnabled,
                                          SyncFrequencyMinutes = tms.SyncFrequencyMinutes,
                                          EvidenceRetentionDays = tms.EvidenceRetentionDays,
                                          CustomConfiguration = tms.CustomConfiguration
                                      }).ToListAsync(cancellationToken);

            return GetTenantModeSettingsResult.Success(modeSettings);

        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting mode settings for tenant {TenantId}", typeof(GetTenantModeSettingsQueryHandler), request.TenantId);
            return GetTenantModeSettingsResult.Failure("Error interno del sistema");
        }
    }

    private async Task<PermissionValidationResult> ValidatePermissionsAsync(Guid tenantId, CancellationToken cancellationToken)
    {
        // 1. Validar autenticación
        var currentUserId = _currentUserService.PersonaId;
        if (string.IsNullOrEmpty(currentUserId) || !Guid.TryParse(currentUserId, out var currentUserGuid))
        {
            return PermissionValidationResult.Invalid("Usuario no autenticado");
        }

        var currentUser = await _context.Personas
            .Include(u => u.Tenant)
            .FirstOrDefaultAsync(u => u.PersonaId == currentUserGuid, cancellationToken);

        if (currentUser == null)
        {
            return PermissionValidationResult.Invalid("Usuario actual no encontrado");
        }

        // 2. Validar permisos
        var userRoles = await _permissionService.GetUserActiveRolesAsync(currentUserGuid);
        var canManageSettings = userRoles.Contains("ADMIN") || userRoles.Contains("SUPER_ADMIN");

        if (!canManageSettings)
        {
            return PermissionValidationResult.Invalid("Solo administradores pueden ver configuraciones del tenant");
        }

        // 3. Validar acceso al tenant
        if (currentUser.TenantId == null)
        {
            // SUPER_ADMIN: puede acceder a cualquier tenant
            var targetTenant = await _context.Tenants
                .FirstOrDefaultAsync(t => t.TenantId == tenantId && t.IsActive, cancellationToken);

            if (targetTenant == null)
            {
                return PermissionValidationResult.Invalid("El tenant especificado no existe o no está activo");
            }
        }
        else
        {
            // ADMIN: solo puede acceder a su propio tenant
            if (currentUser.TenantId.Value != tenantId)
            {
                return PermissionValidationResult.Invalid("No tiene permisos para acceder a las configuraciones de este tenant");
            }
        }

        return PermissionValidationResult.Valid();
    }
}

// Handler para obtener configuración de un modo específico
public class GetTenantModeSettingQueryHandler : IRequestHandler<GetTenantModeSettingQuery, GetTenantModeSettingResult>
{
    private readonly IApplicationDbContext _context;
    private readonly IUser _currentUserService;
    private readonly IAppLogger _logger;
    private readonly IRolePermissionService _permissionService;

    public GetTenantModeSettingQueryHandler(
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

    public async Task<GetTenantModeSettingResult> Handle(GetTenantModeSettingQuery request, CancellationToken cancellationToken)
    {
        try
        {
            _logger.LogInformation("Getting mode setting {ModeKey} for tenant {TenantId}", typeof(GetTenantModeSettingQueryHandler), request.ModeKey, request.TenantId);

            // 1. Validar autenticación y permisos (duplicar lógica para evitar dependencia circular)
            var permissionResult = await ValidatePermissionsAsync(request.TenantId, cancellationToken);
            if (!permissionResult.IsValid)
            {
                return GetTenantModeSettingResult.Failure(permissionResult.ErrorMessage);
            }

            // 2. Obtener configuración del modo específico
            var modeSetting = await (from tms in _context.TenantModeSettings
                                     join tm in _context.TenantModes on new { tms.TenantId, tms.ModeId } equals new { tm.TenantId, tm.ModeId }
                                     join m in _context.Modes on tms.ModeId equals m.ModeId
                                     where tms.TenantId == request.TenantId && !tms.Archived && tm.IsEnabled
                                           && m.ModeKey.Equals(request.ModeKey)
                                     select new TenantModeSettingDto
                                     {
                                         ModeKey = m.ModeKey,
                                         ModeName = m.Name,
                                         ModeDescription = m.Description,
                                         IsEnabled = tm.IsEnabled,
                                         Priority = tm.Priority,
                                         MaxGroupSize = tms.MaxGroupSize,
                                         AutoConfirmThreshold = tms.AutoConfirmThreshold,
                                         OfflineCapabilityEnabled = tms.OfflineCapabilityEnabled,
                                         SyncFrequencyMinutes = tms.SyncFrequencyMinutes,
                                         EvidenceRetentionDays = tms.EvidenceRetentionDays,
                                         CustomConfiguration = tms.CustomConfiguration
                                     }).FirstOrDefaultAsync(cancellationToken);

            if (modeSetting == null)
            {
                return GetTenantModeSettingResult.Failure($"El modo '{request.ModeKey}' no está configurado para este tenant");
            }

            return GetTenantModeSettingResult.Success(modeSetting);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting mode setting {ModeKey} for tenant {TenantId}", typeof(GetTenantModeSettingQueryHandler), request.ModeKey, request.TenantId);
            return GetTenantModeSettingResult.Failure("Error interno del sistema");
        }
    }

    private async Task<PermissionValidationResult> ValidatePermissionsAsync(Guid tenantId, CancellationToken cancellationToken)
    {
        // 1. Validar autenticación
        var currentUserId = _currentUserService.PersonaId;
        if (string.IsNullOrEmpty(currentUserId) || !Guid.TryParse(currentUserId, out var currentUserGuid))
        {
            return PermissionValidationResult.Invalid("Usuario no autenticado");
        }

        var currentUser = await _context.Personas
            .Include(u => u.Tenant)
            .FirstOrDefaultAsync(u => u.PersonaId == currentUserGuid, cancellationToken);

        if (currentUser == null)
        {
            return PermissionValidationResult.Invalid("Usuario actual no encontrado");
        }

        // 2. Validar permisos
        var userRoles = await _permissionService.GetUserActiveRolesAsync(currentUserGuid);
        var canManageSettings = userRoles.Contains("ADMIN") || userRoles.Contains("SUPER_ADMIN");

        if (!canManageSettings)
        {
            return PermissionValidationResult.Invalid("Solo administradores pueden ver configuraciones del tenant");
        }

        // 3. Validar acceso al tenant
        if (currentUser.TenantId == null)
        {
            // SUPER_ADMIN: puede acceder a cualquier tenant
            var targetTenant = await _context.Tenants
                .FirstOrDefaultAsync(t => t.TenantId == tenantId && t.IsActive, cancellationToken);

            if (targetTenant == null)
            {
                return PermissionValidationResult.Invalid("El tenant especificado no existe o no está activo");
            }
        }
        else
        {
            // ADMIN: solo puede acceder a su propio tenant
            if (currentUser.TenantId.Value != tenantId)
            {
                return PermissionValidationResult.Invalid("No tiene permisos para acceder a las configuraciones de este tenant");
            }
        }

        return PermissionValidationResult.Valid();
    }
}

// DTOs y Results
public class TenantModeSettingDto
{
    public string ModeKey { get; set; } = string.Empty;
    public string ModeName { get; set; } = string.Empty;
    public string? ModeDescription { get; set; }
    public bool IsEnabled { get; set; }
    public int Priority { get; set; }
    public int? MaxGroupSize { get; set; }
    public decimal? AutoConfirmThreshold { get; set; }
    public bool OfflineCapabilityEnabled { get; set; }
    public int SyncFrequencyMinutes { get; set; }
    public int EvidenceRetentionDays { get; set; }
    public string? CustomConfiguration { get; set; }
}

public class GetTenantModeSettingsResult
{
    public bool IsSuccess { get; set; }
    public string Message { get; set; } = string.Empty;
    public List<TenantModeSettingDto>? ModeSettings { get; set; }

    public static GetTenantModeSettingsResult Success(List<TenantModeSettingDto> settings)
    {
        return new GetTenantModeSettingsResult
        {
            IsSuccess = true,
            Message = "Configuraciones de modos obtenidas exitosamente",
            ModeSettings = settings
        };
    }

    public static GetTenantModeSettingsResult Failure(string message)
    {
        return new GetTenantModeSettingsResult
        {
            IsSuccess = false,
            Message = message
        };
    }
}

public class GetTenantModeSettingResult
{
    public bool IsSuccess { get; set; }
    public string Message { get; set; } = string.Empty;
    public TenantModeSettingDto? ModeSetting { get; set; }

    public static GetTenantModeSettingResult Success(TenantModeSettingDto setting)
    {
        return new GetTenantModeSettingResult
        {
            IsSuccess = true,
            Message = "Configuración de modo obtenida exitosamente",
            ModeSetting = setting
        };
    }

    public static GetTenantModeSettingResult Failure(string message)
    {
        return new GetTenantModeSettingResult
        {
            IsSuccess = false,
            Message = message
        };
    }
}

// Helper para validación de permisos
public class PermissionValidationResult
{
    public bool IsValid { get; set; }
    public string ErrorMessage { get; set; } = string.Empty;

    public static PermissionValidationResult Valid() => new() { IsValid = true };
    public static PermissionValidationResult Invalid(string error) => new() { IsValid = false, ErrorMessage = error };
}
