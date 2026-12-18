using CleanArchitecture.Domain.Enums;

namespace CleanArchitecture.Application.Common.Interfaces;

/// <summary>
/// Resuelve si una empresa tiene una feature prendida.
///
/// Hay dos metodos porque hay dos situaciones distintas, y conviene que la diferencia sea
/// explicita en el nombre:
///
/// - <see cref="IsEnabledForCurrentUserAsync"/> para los puntos donde el tenant sale del
///   usuario autenticado. Centraliza el bypass de SUPER_ADMIN y el fail-closed, para que
///   el behaviour, el filtro de endpoint y cualquier chequeo nuevo no los reimplementen.
///
/// - <see cref="IsEnabledAsync"/> para los cuatro puntos donde no hay usuario y el tenant
///   se resuelve de otra cosa: los webhooks de dispositivos, la API publica (que lo saca
///   de la API key) y el marcaje por supervisor (que lo toma de la persona, nunca del
///   body del request).
/// </summary>
public interface IFeatureFlagService
{
    /// <summary>
    /// Tenant explicito. Devuelve false si el tenant no existe (fail-closed).
    /// No aplica bypass de SUPER_ADMIN: en estos puntos no hay usuario autenticado.
    /// </summary>
    Task<bool> IsEnabledAsync(Guid tenantId, TenantFeature feature, CancellationToken cancellationToken = default);

    /// <summary>
    /// Tenant del usuario autenticado.
    ///
    /// Un SUPER_ADMIN pasa siempre. El chequeo va ANTES de resolver el tenant, porque un
    /// SUPER_ADMIN tiene TenantId en null y el fail-closed lo rechazaria.
    ///
    /// Si no se puede resolver el tenant, devuelve false.
    /// </summary>
    Task<bool> IsEnabledForCurrentUserAsync(TenantFeature feature, CancellationToken cancellationToken = default);
}
