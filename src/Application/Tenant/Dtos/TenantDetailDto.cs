using CleanArchitecture.Domain.Enums;

namespace CleanArchitecture.Application.Tenants.Dtos;

public class TenantDetailDto
{
    public Guid TenantId { get; set; }
    public string TenantCode { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public IndustryType Industry { get; set; }
    public string Timezone { get; set; } = string.Empty;
    public bool IsActive { get; set; }
    public int MaxUsers { get; set; }
    public int MaxPersons { get; set; }
    public DateTime Created { get; set; }
    public string? CreatedBy { get; set; }
    public DateTime? LastModified { get; set; }
    public string? LastModifiedBy { get; set; }

    // Overtime policy
    public bool OvertimeEnabled { get; set; }
    public int OvertimeRoundingMinutes { get; set; }
    public string OvertimeRoundingMode { get; set; } = string.Empty;
    public int OvertimeMinimumMinutes { get; set; }
    public bool OvertimeRequiresApproval { get; set; }
    public int OvertimeAutoApproveThresholdMinutes { get; set; }
    public string OvertimePaymentMode { get; set; } = string.Empty;

    /// <summary>
    /// Los 7 feature flags. Misma forma que en el login (`persona.tenantConfig.features`)
    /// a proposito: el frontend reusa el mismo tipo y la misma lectura en los dos lugares.
    /// </summary>
    public CleanArchitecture.Application.Personas.Dtos.TenantFeaturesDto Features { get; set; } = new();

    // Configuraciones
    public TenantBiometricSettingsDto? BiometricSettings { get; set; }
    public TenantGeolocationSettingsDto? GeolocationSettings { get; set; }
    public List<TenantModeDto> EnabledModes { get; set; } = new();

    // Administrador principal del tenant
    public TenantAdminInfoDto? Administrator { get; set; }
}

public class TenantAdminInfoDto
{
    public Guid UserId { get; set; }
    public string Email { get; set; } = string.Empty;
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string FullName => $"{FirstName} {LastName}".Trim();
    public bool IsActive { get; set; }
    public DateTimeOffset Created { get; set; }
}

public class TenantModeDto
{
    public int ModeId { get; set; }
    public string ModeKey { get; set; } = string.Empty;
    public string ModeName { get; set; } = string.Empty;
    public bool IsEnabled { get; set; }
    public int Priority { get; set; }
    public TenantModeSettingsDto? Settings { get; set; }
}

public class TenantBiometricSettingsDto
{
    public decimal FacialRecognitionThreshold { get; set; }
    public decimal DeviceBiometricThreshold { get; set; }
    public bool PinFallbackEnabled { get; set; }
    public bool RequirePhotoEvidence { get; set; }
    public bool AllowCustomThresholdsByPerson { get; set; }
    public decimal MinAllowedThreshold { get; set; }
    public decimal MaxAllowedThreshold { get; set; }
    public int BiometricRetryLimit { get; set; }
}

public class TenantGeolocationSettingsDto
{
    public int DefaultRadiusMeters { get; set; }
    public GeoValidationMode ValidationMode { get; set; }
    public bool AllowCustomRadiusByGroup { get; set; }
}

public class TenantModeSettingsDto
{
    public int? MaxGroupSize { get; set; }
    public decimal? AutoConfirmThreshold { get; set; }
    public bool OfflineCapabilityEnabled { get; set; }
    public int SyncFrequencyMinutes { get; set; }
    public int EvidenceRetentionDays { get; set; }
    public string? CustomConfiguration { get; set; }
}
