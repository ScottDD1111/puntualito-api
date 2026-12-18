namespace CleanArchitecture.Domain.Enums;

public enum AttendanceValidationType
{
    DUPLICATE_CHECK = 1,
    GEOLOCATION = 2,
    BIOMETRIC = 3,
    SCHEDULE = 4,
    STATE_TRANSITION = 5
}
