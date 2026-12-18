using System;
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Tenants.Dtos;
using CleanArchitecture.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using CleanArchitecture.Application.Common.Exceptions;

namespace CleanArchitecture.Application.Features.Tenants.Queries.GetTenantById;

public record GetTenantByIdQuery : IRequest<TenantDetailDto>
{
    public Guid TenantId { get; init; }
}

public class GetTenantByIdQueryHandler : IRequestHandler<GetTenantByIdQuery, TenantDetailDto>
{
    private readonly IApplicationDbContext _context;
    private readonly IUser _currentUserService;

    public GetTenantByIdQueryHandler(
        IApplicationDbContext context,
        IUser currentUserService)
    {
        _context = context;
        _currentUserService = currentUserService;
    }

    public async Task<TenantDetailDto> Handle(GetTenantByIdQuery request, CancellationToken cancellationToken)
    {
        // Validar permisos
        await ValidatePermissionsAsync(cancellationToken);

        var tenant = await _context.Tenants
            .AsNoTracking()
            .FirstOrDefaultAsync(t => t.TenantId == request.TenantId, cancellationToken);

        if (tenant == null)
        {
            throw new NotFoundException(nameof(Tenant), request.TenantId.ToString());
        }

        // Obtener TenantModes
        var tenantModes = await _context.TenantModes
            .Include(tm => tm.Mode)
            .AsNoTracking()
            .Where(tm => tm.TenantId == request.TenantId)
            .ToListAsync(cancellationToken);

        // Obtener configuraciones
        var biometricSettings = await _context.TenantBiometricSettings
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.TenantId == request.TenantId, cancellationToken);

        var geolocationSettings = await _context.TenantGeolocationSettings
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.TenantId == request.TenantId, cancellationToken);

        var modeSettings = await _context.TenantModeSettings
            .Include(ms => ms.Mode)
            .AsNoTracking()
            .Where(ms => ms.TenantId == request.TenantId)
            .ToListAsync(cancellationToken);

        // Obtener el administrador principal del tenant (primer usuario con rol ADMIN)
        var adminUser = await _context.Personas
            .Include(u => u.PersonaRoles!)
                .ThenInclude(ur => ur.Role)
            .AsNoTracking()
            .Where(u => u.TenantId == request.TenantId &&
                        u.PersonaRoles != null &&
                        u.PersonaRoles.Any(ur => ur.IsActive && ur.Role!.RoleKey == "ADMIN"))
            .OrderBy(u => u.Created)
            .FirstOrDefaultAsync(cancellationToken);

        // Mapear a DTO
        return new TenantDetailDto
        {
            TenantId = tenant.TenantId,
            TenantCode = tenant.TenantCode,
            Name = tenant.Name,
            Industry = tenant.Industry,
            Timezone = tenant.Timezone,
            IsActive = tenant.IsActive,
            MaxUsers = tenant.MaxUsers,
            MaxPersons = tenant.MaxPersons,
            Created = tenant.Created.DateTime,
            CreatedBy = tenant.CreatedBy,
            LastModified = tenant.LastModified.DateTime,
            LastModifiedBy = tenant.LastModifiedBy,

            OvertimeEnabled = tenant.OvertimeEnabled,
            OvertimeRoundingMinutes = tenant.OvertimeRoundingMinutes,
            OvertimeRoundingMode = tenant.OvertimeRoundingMode.ToString(),
            OvertimeMinimumMinutes = tenant.OvertimeMinimumMinutes,
            OvertimeRequiresApproval = tenant.OvertimeRequiresApproval,
            OvertimeAutoApproveThresholdMinutes = tenant.OvertimeAutoApproveThresholdMinutes,
            OvertimePaymentMode = tenant.OvertimePaymentMode.ToString(),

            Features = CleanArchitecture.Application.Personas.Dtos.TenantFeaturesDto.From(tenant),

            BiometricSettings = biometricSettings == null ? null : new CleanArchitecture.Application.Tenants.Dtos.TenantBiometricSettingsDto
            {
                FacialRecognitionThreshold = biometricSettings.FacialRecognitionThreshold,
                DeviceBiometricThreshold = biometricSettings.DeviceBiometricThreshold,
                PinFallbackEnabled = biometricSettings.PinFallbackEnabled,
                RequirePhotoEvidence = biometricSettings.RequirePhotoEvidence,
                AllowCustomThresholdsByPerson = biometricSettings.AllowCustomThresholdsByPerson,
                MinAllowedThreshold = biometricSettings.MinAllowedThreshold,
                MaxAllowedThreshold = biometricSettings.MaxAllowedThreshold,
                BiometricRetryLimit = biometricSettings.BiometricRetryLimit
            },

            GeolocationSettings = geolocationSettings == null ? null : new CleanArchitecture.Application.Tenants.Dtos.TenantGeolocationSettingsDto
            {
                DefaultRadiusMeters = geolocationSettings.DefaultRadiusMeters,
                ValidationMode = geolocationSettings.ValidationMode,
                AllowCustomRadiusByGroup = geolocationSettings.AllowCustomRadiusByGroup
            },

            EnabledModes = tenantModes.Select(tm => new TenantModeDto
            {
                ModeId = tm.ModeId,
                ModeKey = tm.Mode!.ModeKey,
                ModeName = tm.Mode!.Name,
                IsEnabled = tm.IsEnabled,
                Priority = tm.Priority,
                Settings = modeSettings
                     .Where(ms => ms.ModeId == tm.ModeId)
                     .Select(ms => new CleanArchitecture.Application.Tenants.Dtos.TenantModeSettingsDto
                     {
                         MaxGroupSize = ms.MaxGroupSize,
                         AutoConfirmThreshold = ms.AutoConfirmThreshold,
                         OfflineCapabilityEnabled = ms.OfflineCapabilityEnabled,
                         SyncFrequencyMinutes = ms.SyncFrequencyMinutes,
                         EvidenceRetentionDays = ms.EvidenceRetentionDays,
                         CustomConfiguration = ms.CustomConfiguration
                     })
                     .FirstOrDefault()
            }).ToList(),

            Administrator = adminUser == null ? null : new TenantAdminInfoDto
            {
                UserId = adminUser.PersonaId,
                Email = adminUser.Email ?? string.Empty,
                FirstName = adminUser.FirstName,
                LastName = adminUser.LastName,
                IsActive = adminUser.IsActive,
                Created = adminUser.Created
            }
        };
    }

    private async Task ValidatePermissionsAsync(CancellationToken cancellationToken)
    {
        var currentUserId = _currentUserService.PersonaId;
        if (string.IsNullOrEmpty(currentUserId) || !Guid.TryParse(currentUserId, out var userGuid))
        {
            throw new UnauthorizedAccessException("Usuario no autenticado");
        }

        var user = await _context.Personas
            .Include(u => u.PersonaRoles!)
                .ThenInclude(ur => ur.Role)
            .FirstOrDefaultAsync(u => u.PersonaId == userGuid, cancellationToken);

        if (user == null)
        {
            throw new UnauthorizedAccessException("Usuario no encontrado");
        }

        var isSuperAdmin = user.PersonaRoles != null && user.PersonaRoles
            .Any(ur => ur.IsActive &&
                      !ur.IsExpired() &&
                      ur.Role!.RoleKey == "SUPER_ADMIN");

        if (!isSuperAdmin)
        {
            // Era `throw new Exception(...)`, y el catch generico del endpoint lo convertia en
            // un 500 con el mensaje adentro del detail. O sea: la respuesta decia "error
            // interno del servidor" cuando en realidad el servidor habia funcionado bien y la
            // respuesta correcta era 403. Un 500 ademas invita a reintentar algo que nunca va
            // a andar, y ensucia cualquier alerta que cuente errores 5xx.
            //
            // No hace falta ocultar que el recurso existe: este chequeo corre ANTES de buscar
            // el tenant, asi que un 403 no dice nada sobre si ese id existe o no.
            throw new ForbiddenAccessException("Solo SUPER_ADMIN puede ver detalles de tenants");
        }
    }
}
