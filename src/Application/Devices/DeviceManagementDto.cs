namespace CleanArchitecture.Application.Devices;

public class DeviceListDto
{
    public Guid DeviceId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string PhysicalDeviceId { get; set; } = string.Empty;
    public string DeviceType { get; set; } = string.Empty;
    public Guid? GroupId { get; set; }
    public string? GroupName { get; set; }
    public bool IsActive { get; set; }
    public DateTime? LastSeen { get; set; }
    public DateTime? LastSyncAt { get; set; }
    public bool ClockSkewDetected { get; set; }
    public string? Timezone { get; set; }
}

public class DeviceDetailDto
{
    public Guid DeviceId { get; set; }
    public Guid TenantId { get; set; }
    public string PhysicalDeviceId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string DeviceType { get; set; } = string.Empty;
    public bool IsActive { get; set; }
    public decimal? GeoLat { get; set; }
    public decimal? GeoLng { get; set; }
    public string? ApiKey { get; set; }
    public string? Timezone { get; set; }
    public Guid? GroupId { get; set; }
    public string? GroupName { get; set; }
    public DateTime? LastSyncAt { get; set; }
    public int? ClockSkewSeconds { get; set; }
    public bool ClockSkewDetected { get; set; }
    public DateTime? LastSeen { get; set; }
    public string Platform { get; set; } = string.Empty;
    public string Model { get; set; } = string.Empty;
    public bool RequiresBiometric { get; set; }
    public bool SupportsOffline { get; set; }
    public Guid? AssignedPersonaId { get; set; }
    public bool IsApproved { get; set; }
    public string WebhookUrl { get; set; } = string.Empty;
    public DateTimeOffset Created { get; set; }
    public DateTimeOffset LastModified { get; set; }
}

public class CreateDeviceDto
{
    public string Name { get; set; } = string.Empty;
    public string PhysicalDeviceId { get; set; } = string.Empty;
    public string DeviceType { get; set; } = "BIOMETRIC_TERMINAL";
    public Guid? GroupId { get; set; }
    public decimal? GeoLat { get; set; }
    public decimal? GeoLng { get; set; }
    public string? Timezone { get; set; }
    public string? ApiKey { get; set; }
    public string? Description { get; set; }
}

public class UpdateDeviceDto
{
    public string Name { get; set; } = string.Empty;
    public string PhysicalDeviceId { get; set; } = string.Empty;
    public string DeviceType { get; set; } = "BIOMETRIC_TERMINAL";
    public Guid? GroupId { get; set; }
    public decimal? GeoLat { get; set; }
    public decimal? GeoLng { get; set; }
    public string? Timezone { get; set; }
    public string? ApiKey { get; set; }
    public string? Description { get; set; }
    public bool IsActive { get; set; } = true;
}

public class DeviceResult
{
    public bool IsSuccess { get; }
    public string ErrorMessage { get; }
    public Guid? DeviceId { get; }
    public DeviceDetailDto? Device { get; }

    private DeviceResult(bool isSuccess, string errorMessage, Guid? deviceId, DeviceDetailDto? device)
    {
        IsSuccess = isSuccess;
        ErrorMessage = errorMessage;
        DeviceId = deviceId;
        Device = device;
    }

    public static DeviceResult Success(Guid deviceId, DeviceDetailDto? device) =>
        new(true, string.Empty, deviceId, device);

    public static DeviceResult Failure(string errorMessage) =>
        new(false, errorMessage, null, null);
}

public class DeviceRawLogDto
{
    public Guid DeviceRawLogId { get; set; }
    public string DeviceSerialNumber { get; set; } = string.Empty;
    public string TableType { get; set; } = string.Empty;
    public int RecordCount { get; set; }
    public DateTime ReceivedAt { get; set; }
    public int? ClockSkewSeconds { get; set; }
    public bool Processed { get; set; }
    public DateTime? ProcessedAt { get; set; }
    public int ProcessedCount { get; set; }
    public int ErrorCount { get; set; }
    public string? ErrorDetails { get; set; }
}

public class UnmatchedDeviceLogDto
{
    public Guid UnmatchedDeviceLogId { get; set; }
    public string DeviceSerialNumber { get; set; } = string.Empty;
    public Guid? DeviceId { get; set; }
    public string Pin { get; set; } = string.Empty;
    public DateTime DeviceTimestamp { get; set; }
    public string RawLine { get; set; } = string.Empty;
    public string Reason { get; set; } = string.Empty;
    public bool Resolved { get; set; }
    public DateTime? ResolvedAt { get; set; }
    public Guid? ResolvedPersonaId { get; set; }
    public DateTime CreatedAt { get; set; }
}
