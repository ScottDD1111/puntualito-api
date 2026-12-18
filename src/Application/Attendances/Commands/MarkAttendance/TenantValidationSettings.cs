namespace CleanArchitecture.Application.Attendances.Commands.MarkAttendance;

public class TenantValidationSettings
{
    public bool HasScheduleValidation { get; set; }
    public bool RequireGeoValidation { get; set; }
    public bool StrictGeoValidation { get; set; }
    public bool RequireBiometricValidation { get; set; }
}
