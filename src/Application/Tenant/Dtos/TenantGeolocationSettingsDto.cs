using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Enums;

/// <summary>
/// DTO simplificado para configuración de geolocalización
/// </summary>
public record TenantGeolocationSettingsDto
{
    /// <summary>
    /// Radio por defecto en metros para validación de ubicación
    /// </summary>
    public int DefaultRadiusMeters { get; init; } = 500;

    /// <summary>
    /// Modo de validación: Disabled, Permissive, Strict
    /// </summary>
    public GeoValidationMode ValidationMode { get; init; } = GeoValidationMode.Permissive;

    /// <summary>Margen de GPS a partir del cual la lectura se descarta por inservible.</summary>
    public decimal GeoAccuracyThreshold { get; init; } = TenantGeolocationSettings.SystemGeoAccuracyThreshold;

    /// <summary>
    /// Permite configurar radio personalizado por grupo
    /// </summary>
    public bool AllowCustomRadiusByGroup { get; init; } = true;
}
