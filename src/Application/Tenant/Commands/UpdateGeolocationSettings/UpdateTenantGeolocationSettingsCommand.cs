using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Enums;

namespace CleanArchitecture.Application.Tenants.Commands.UpdateGeolocationSettings;

/// <summary>
/// Comando simplificado para actualizar configuración de geolocalización
/// </summary>
public record UpdateTenantGeolocationSettingsCommand : IRequest<UpdateTenantGeolocationSettingsResult>
{
    public Guid TenantId { get; init; }

    /// <summary>
    /// Radio por defecto en metros (50-2000)
    /// </summary>
    public int DefaultRadiusMeters { get; init; } = 500;

    /// <summary>
    /// Modo de validación: Disabled, Permissive, Strict
    /// </summary>
    public GeoValidationMode ValidationMode { get; init; } = GeoValidationMode.Permissive;

    /// <summary>
    /// Margen de GPS a partir del cual la lectura se descarta por inservible. Hasta ahora este
    /// valor no se podia cambiar desde ningun comando ni DTO: el unico remedio era un UPDATE a
    /// mano en la base.
    /// </summary>
    public decimal GeoAccuracyThreshold { get; init; } = TenantGeolocationSettings.SystemGeoAccuracyThreshold;

    /// <summary>
    /// Permite configurar radio personalizado por grupo
    /// </summary>
    public bool AllowCustomRadiusByGroup { get; init; } = true;
}
