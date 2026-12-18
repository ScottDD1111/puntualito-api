using CleanArchitecture.Application.Common.Interfaces;

namespace CleanArchitecture.Infrastructure.Services;

/// <summary>
/// Implementación del servicio de contexto de tenant.
/// Usa AsyncLocal para mantener el TenantId en el contexto de la petición actual.
/// </summary>
public class TenantContextService : ITenantContextService
{
    // AsyncLocal asegura que cada request tenga su propio valor de TenantId
    // Es thread-safe y funciona con async/await
    private static readonly AsyncLocal<Guid?> _tenantId = new();

    public Guid? GetTenantId()
    {
        return _tenantId.Value;
    }

    public void SetTenantId(Guid tenantId)
    {
        _tenantId.Value = tenantId;
    }
}
