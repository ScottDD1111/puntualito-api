using CleanArchitecture.Application.Common.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Application.Tenants.Queries.GetGeolocationSettings;

public record GetTenantGeolocationSettingsQuery(Guid TenantId) : IRequest<GetTenantGeolocationSettingsResult>;

public class GetTenantGeolocationSettingsQueryHandler : IRequestHandler<GetTenantGeolocationSettingsQuery, GetTenantGeolocationSettingsResult>
{
    private readonly IApplicationDbContext _context;
    private readonly IUser _currentUserService;
    private readonly IAppLogger _logger;
    private readonly IRolePermissionService _permissionService;

    public GetTenantGeolocationSettingsQueryHandler(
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

    public async Task<GetTenantGeolocationSettingsResult> Handle(GetTenantGeolocationSettingsQuery request, CancellationToken cancellationToken)
    {
        try
        {
            _logger.LogInformation("Getting geolocation settings for tenant {TenantId}", typeof(GetTenantGeolocationSettingsQueryHandler), request.TenantId);

            // 1. Validar autenticación
            var currentUserId = _currentUserService.PersonaId;
            if (string.IsNullOrEmpty(currentUserId) || !Guid.TryParse(currentUserId, out var currentUserGuid))
            {
                return GetTenantGeolocationSettingsResult.Failure("Usuario no autenticado");
            }

            var currentUser = await _context.Personas
                .Include(u => u.Tenant)
                .FirstOrDefaultAsync(u => u.PersonaId == currentUserGuid, cancellationToken);

            if (currentUser == null)
            {
                return GetTenantGeolocationSettingsResult.Failure("Usuario actual no encontrado");
            }

            // 2. Validar permisos: Solo ADMIN y SUPER_ADMIN pueden ver configuraciones
            var userRoles = await _permissionService.GetUserActiveRolesAsync(currentUserGuid);
            var canManageSettings = userRoles.Contains("ADMIN") || userRoles.Contains("SUPER_ADMIN");

            if (!canManageSettings)
            {
                return GetTenantGeolocationSettingsResult.Failure("Solo administradores pueden ver configuraciones del tenant");
            }

            // 3. Validar acceso al tenant
            if (currentUser.TenantId == null)
            {
                // SUPER_ADMIN: puede acceder a cualquier tenant, verificar que existe
                var targetTenant = await _context.Tenants
                    .FirstOrDefaultAsync(t => t.TenantId == request.TenantId && t.IsActive, cancellationToken);

                if (targetTenant == null)
                {
                    return GetTenantGeolocationSettingsResult.Failure("El tenant especificado no existe o no está activo");
                }
            }
            else
            {
                // ADMIN: solo puede acceder a su propio tenant
                if (currentUser.TenantId.Value != request.TenantId)
                {
                    return GetTenantGeolocationSettingsResult.Failure("No tiene permisos para acceder a las configuraciones de este tenant");
                }
            }

            // 4. Obtener configuraciones
            var settings = await _context.TenantGeolocationSettings
                .FirstOrDefaultAsync(s => s.TenantId == request.TenantId && !s.Archived, cancellationToken);

            if (settings == null)
            {
                return GetTenantGeolocationSettingsResult.Failure("Configuraciones de geolocalización no encontradas");
            }

            var settingsDto = new TenantGeolocationSettingsDto
            {
                DefaultRadiusMeters = settings.DefaultRadiusMeters,
                ValidationMode = settings.ValidationMode,
                AllowCustomRadiusByGroup = settings.AllowCustomRadiusByGroup
            };

            return GetTenantGeolocationSettingsResult.Success(settingsDto);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting geolocation settings for tenant {TenantId}", typeof(GetTenantGeolocationSettingsQueryHandler), request.TenantId);
            return GetTenantGeolocationSettingsResult.Failure("Error interno del sistema");
        }
    }
}
