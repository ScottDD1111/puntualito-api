namespace CleanArchitecture.Application.Common.Models;

public class TenantValidationSettings
{
    public bool HasScheduleValidation { get; set; }
    public bool RequireGeoValidation { get; set; }
    public bool StrictGeoValidation { get; set; }
    public bool RequireBiometricValidation { get; set; }
}
