public enum SyncResultStatus
{
    Success = 1,
    Duplicate = 2,
    ValidationFailed = 3,
    SecurityDenied = 4,
    DeviceMismatch = 5,
    TimestampInvalid = 6,
    GeolocationInvalid = 7,
    PersonNotFound = 8,
    TenantMismatch = 9,
    ServerError = 10
}
