using CleanArchitecture.Application.HourlyRates;
using CleanArchitecture.Domain.Enums;

namespace CleanArchitecture.Application.Common.Interfaces;

public interface IEarningsCalculationService
{
    /// <summary>
    /// Resolves the applicable hourly rate for a persona on a given date.
    /// Resolution priority: Persona > Group > Tenant default.
    /// </summary>
    Task<ResolvedHourlyRateDto?> ResolveRateAsync(
        Guid personaId,
        DateOnly workDate,
        RateType rateType = RateType.Regular,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Calculates earnings for a daily attendance summary.
    /// </summary>
    Task<EarningsCalculationResult> CalculateEarningsAsync(
        Guid dailyAttendanceSummaryId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Calculates total earnings for a persona in a date range.
    /// </summary>
    Task<PeriodEarningsResult> CalculatePeriodEarningsAsync(
        Guid personaId,
        DateOnly startDate,
        DateOnly endDate,
        CancellationToken cancellationToken = default);
}

public class EarningsCalculationResult
{
    public int RegularMinutes { get; set; }
    public int OvertimeMinutes { get; set; }
    public decimal RegularEarnings { get; set; }
    public decimal OvertimeEarnings { get; set; }
    public decimal TotalEarnings { get; set; }
    public string Currency { get; set; } = string.Empty;
    public string ResolvedFrom { get; set; } = string.Empty;
    public bool HasRate { get; set; }
    public decimal ShiftRateMultiplier { get; set; } = 1.0m;
    public decimal EffectiveRegularRate { get; set; }
    public decimal EffectiveOvertimeRate { get; set; }
}

public class PeriodEarningsResult
{
    public Guid PersonaId { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public int TotalMinutesWorked { get; set; }
    public int TotalOvertimeMinutes { get; set; }
    public decimal TotalRegularEarnings { get; set; }
    public decimal TotalOvertimeEarnings { get; set; }
    public decimal GrandTotalEarnings { get; set; }
    public string Currency { get; set; } = string.Empty;
    public List<DailyEarningsBreakdown> DailyBreakdown { get; set; } = new();
}

public class DailyEarningsBreakdown
{
    public DateOnly WorkDate { get; set; }
    public int MinutesWorked { get; set; }
    public int OvertimeMinutes { get; set; }
    public decimal Earnings { get; set; }
}
