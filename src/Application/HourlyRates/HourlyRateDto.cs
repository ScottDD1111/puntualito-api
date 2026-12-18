using CleanArchitecture.Domain.Enums;

namespace CleanArchitecture.Application.HourlyRates;

public class HourlyRateDto
{
    public Guid HourlyRateId { get; set; }
    public Guid TenantId { get; set; }
    public Guid? GroupId { get; set; }
    public string? GroupName { get; set; }
    public Guid? EmployeeCategoryId { get; set; }
    public string? EmployeeCategoryName { get; set; }
    public string? EmployeeCategoryCode { get; set; }
    public Guid? PersonaId { get; set; }
    public string? PersonaFullName { get; set; }
    public RateType RateType { get; set; }
    public string RateTypeName => RateType.ToString();
    public decimal RatePerHour { get; set; }
    public string Currency { get; set; } = string.Empty;
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public int? OvertimeAfterMinutes { get; set; }
    public decimal? OvertimeMultiplier { get; set; }
    public bool IsActive { get; set; }
    public string? Description { get; set; }
    public string ScopeLevel { get; set; } = string.Empty;
    public DateTimeOffset Created { get; set; }
    public DateTimeOffset LastModified { get; set; }
}

public class HourlyRateResult
{
    public bool IsSuccess { get; }
    public string ErrorMessage { get; }
    public Guid? HourlyRateId { get; }
    public HourlyRateDto? HourlyRate { get; }

    private HourlyRateResult(bool isSuccess, string errorMessage, Guid? hourlyRateId, HourlyRateDto? hourlyRate)
    {
        IsSuccess = isSuccess;
        ErrorMessage = errorMessage;
        HourlyRateId = hourlyRateId;
        HourlyRate = hourlyRate;
    }

    public static HourlyRateResult Success(Guid hourlyRateId, HourlyRateDto hourlyRate) =>
        new(true, string.Empty, hourlyRateId, hourlyRate);

    public static HourlyRateResult Failure(string errorMessage) =>
        new(false, errorMessage, null, null);
}

/// <summary>
/// DTO for resolved rate (after hierarchical resolution).
/// </summary>
public class ResolvedHourlyRateDto
{
    public decimal RatePerHour { get; set; }
    public string Currency { get; set; } = string.Empty;
    public RateType RateType { get; set; }
    public string ResolvedFrom { get; set; } = string.Empty;
    public Guid? SourceRateId { get; set; }
    public int? OvertimeAfterMinutes { get; set; }
    public decimal? OvertimeMultiplier { get; set; }
}
