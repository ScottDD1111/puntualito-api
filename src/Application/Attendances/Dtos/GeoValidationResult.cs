namespace CleanArchitecture.Application.Attendances.Dtos;

public class GeoValidationResult
{
    public bool IsGeoValid { get; set; }
    public decimal GeoDistanceMeters { get; set; }
    public int GeoRadiusUsed { get; set; }
    public Guid? LocationId { get; set; }
    public bool RequiresApproval { get; set; }
    public string? ApprovalReason { get; set; }

    public static GeoValidationResult Disabled() => new()
    {
        IsGeoValid = true,
        GeoDistanceMeters = 0,
        GeoRadiusUsed = 0,
        LocationId = null,
        RequiresApproval = false,
        ApprovalReason = null
    };

    public static GeoValidationResult NoLocationsConfigured() => new()
    {
        IsGeoValid = true,
        GeoDistanceMeters = 0,
        GeoRadiusUsed = 0,
        LocationId = null,
        RequiresApproval = false,
        ApprovalReason = null
    };
}
