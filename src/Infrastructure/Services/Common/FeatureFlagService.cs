using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Infrastructure.Services;

/// <summary>
/// Lee los feature flags de la fila del Tenant. Contrato:
/// docs/07-contrato-feature-flags.md (carpeta padre).
///
/// SIN CACHE a proposito (seccion 10 del contrato): son 7 booleanos en una fila que ya se
/// consulta en cada request por otros motivos, y un cache agregaria 30 a 60 segundos de
/// staleness justo en el momento mas visible del producto — la demo donde se prende un
/// interruptor delante del cliente y tiene que aparecer ya.
///
/// El tenant se resuelve con ICurrentUserService y NO con ITenantContextService: ese
/// servicio esta registrado como Scoped pero guarda el valor en un static AsyncLocal que
/// nunca se limpia, asi que cualquier scope creado dentro de un Task.Run hereda el tenant
/// del request padre. El proyecto tiene fire-and-forget real, o sea que un gate apoyado
/// ahi podria evaluar el flag contra otro tenant.
/// </summary>
public class FeatureFlagService : IFeatureFlagService
{
    private const string SuperAdminRoleKey = "SUPER_ADMIN";

    private readonly IApplicationDbContext _context;
    private readonly ICurrentUserService _currentUser;

    public FeatureFlagService(IApplicationDbContext context, ICurrentUserService currentUser)
    {
        _context = context;
        _currentUser = currentUser;
    }

    public async Task<bool> IsEnabledAsync(
        Guid tenantId,
        TenantFeature feature,
        CancellationToken cancellationToken = default)
    {
        // Se traen los 7 flags de una sola vez en lugar de armar un query por feature:
        // es la misma fila y evita siete proyecciones distintas que hay que mantener.
        var flags = await _context.Tenants
            .AsNoTracking()
            .Where(t => t.TenantId == tenantId)
            .Select(t => new TenantFlags(
                t.LaborCostsEnabled,
                t.FacialRecognitionEnabled,
                t.SupervisorModeEnabled,
                t.BiometricDevicesEnabled,
                t.OvertimeApprovalWorkflowEnabled,
                t.DirectorRoleEnabled,
                t.PublicApiEnabled))
            .FirstOrDefaultAsync(cancellationToken);

        // Tenant inexistente o archivado: fail-closed.
        if (flags is null)
        {
            return false;
        }

        return feature switch
        {
            TenantFeature.LaborCosts => flags.LaborCosts,
            TenantFeature.FacialRecognition => flags.FacialRecognition,
            TenantFeature.SupervisorMode => flags.SupervisorMode,
            TenantFeature.BiometricDevices => flags.BiometricDevices,
            TenantFeature.OvertimeApprovalWorkflow => flags.OvertimeApprovalWorkflow,
            TenantFeature.DirectorRole => flags.DirectorRole,
            TenantFeature.PublicApi => flags.PublicApi,

            // Una feature que el enum no conoce es un error de programacion, no una
            // feature apagada. Fail-closed y explicito, para que no pase inadvertido.
            _ => false
        };
    }

    public async Task<bool> IsEnabledForCurrentUserAsync(
        TenantFeature feature,
        CancellationToken cancellationToken = default)
    {
        // El bypass va PRIMERO: un SUPER_ADMIN tiene TenantId en null, asi que si se
        // resolviera el tenant antes, el fail-closed lo rechazaria.
        if (string.Equals(_currentUser.RoleKey, SuperAdminRoleKey, StringComparison.Ordinal))
        {
            return true;
        }

        var tenantId = _currentUser.TenantId;
        if (tenantId is null)
        {
            return false;
        }

        return await IsEnabledAsync(tenantId.Value, feature, cancellationToken);
    }

    /// <summary>Proyeccion de los 7 flags, para no traer la entidad entera.</summary>
    private sealed record TenantFlags(
        bool LaborCosts,
        bool FacialRecognition,
        bool SupervisorMode,
        bool BiometricDevices,
        bool OvertimeApprovalWorkflow,
        bool DirectorRole,
        bool PublicApi);
}
