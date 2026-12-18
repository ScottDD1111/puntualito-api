using CleanArchitecture.Domain.Enums;

public class GeolocationSettingsSummaryDto
{
    public int DefaultRadiusMeters { get; set; }
    public GeoValidationMode ValidationMode { get; set; }
    public bool AllowCustomRadiusByGroup { get; set; }
}
