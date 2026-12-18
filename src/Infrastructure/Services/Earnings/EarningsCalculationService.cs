using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.HourlyRates;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Infrastructure.Services.Earnings;

public class EarningsCalculationService : IEarningsCalculationService
{
    private readonly IApplicationDbContext _context;
    private readonly IAppLogger _logger;

    public EarningsCalculationService(
        IApplicationDbContext context,
        IAppLogger logger)
    {
        _context = context;
        _logger = logger;
    }

    public async Task<ResolvedHourlyRateDto?> ResolveRateAsync(
        Guid personaId,
        DateOnly workDate,
        RateType rateType = RateType.Regular,
        CancellationToken cancellationToken = default)
    {
        // Get persona to know TenantId, GroupId and EmployeeCategoryId
        var persona = await _context.Personas
            .Where(p => p.PersonaId == personaId)
            .Select(p => new { p.TenantId, p.GroupId, p.EmployeeCategoryId })
            .FirstOrDefaultAsync(cancellationToken);

        if (persona?.TenantId == null)
            return null;

        // 1. Try Persona-specific rate (highest priority)
        var personaRate = await _context.HourlyRates
            .Where(r => r.PersonaId == personaId
                && r.RateType == rateType
                && r.IsActive
                && !r.Archived
                && r.EffectiveFrom <= workDate
                && (r.EffectiveTo == null || r.EffectiveTo >= workDate))
            .OrderByDescending(r => r.EffectiveFrom)
            .FirstOrDefaultAsync(cancellationToken);

        if (personaRate != null)
        {
            return new ResolvedHourlyRateDto
            {
                RatePerHour = personaRate.RatePerHour,
                Currency = personaRate.Currency,
                RateType = personaRate.RateType,
                ResolvedFrom = "Persona",
                SourceRateId = personaRate.HourlyRateId,
                OvertimeAfterMinutes = personaRate.OvertimeAfterMinutes,
                OvertimeMultiplier = personaRate.OvertimeMultiplier
            };
        }

        // 2. Try EmployeeCategory-level rate (second priority)
        if (persona.EmployeeCategoryId.HasValue)
        {
            var categoryRate = await _context.HourlyRates
                .Where(r => r.EmployeeCategoryId == persona.EmployeeCategoryId
                    && r.TenantId == persona.TenantId
                    && r.RateType == rateType
                    && r.IsActive
                    && !r.Archived
                    && r.EffectiveFrom <= workDate
                    && (r.EffectiveTo == null || r.EffectiveTo >= workDate))
                .OrderByDescending(r => r.EffectiveFrom)
                .FirstOrDefaultAsync(cancellationToken);

            if (categoryRate != null)
            {
                return new ResolvedHourlyRateDto
                {
                    RatePerHour = categoryRate.RatePerHour,
                    Currency = categoryRate.Currency,
                    RateType = categoryRate.RateType,
                    ResolvedFrom = "Category",
                    SourceRateId = categoryRate.HourlyRateId,
                    OvertimeAfterMinutes = categoryRate.OvertimeAfterMinutes,
                    OvertimeMultiplier = categoryRate.OvertimeMultiplier
                };
            }
        }

        // 3. Try Group-level rate (third priority)
        if (persona.GroupId.HasValue)
        {
            var groupRate = await _context.HourlyRates
                .Where(r => r.GroupId == persona.GroupId
                    && r.EmployeeCategoryId == null
                    && r.PersonaId == null
                    && r.RateType == rateType
                    && r.IsActive
                    && !r.Archived
                    && r.EffectiveFrom <= workDate
                    && (r.EffectiveTo == null || r.EffectiveTo >= workDate))
                .OrderByDescending(r => r.EffectiveFrom)
                .FirstOrDefaultAsync(cancellationToken);

            if (groupRate != null)
            {
                return new ResolvedHourlyRateDto
                {
                    RatePerHour = groupRate.RatePerHour,
                    Currency = groupRate.Currency,
                    RateType = groupRate.RateType,
                    ResolvedFrom = "Group",
                    SourceRateId = groupRate.HourlyRateId,
                    OvertimeAfterMinutes = groupRate.OvertimeAfterMinutes,
                    OvertimeMultiplier = groupRate.OvertimeMultiplier
                };
            }
        }

        // 4. Fallback to Tenant default (lowest priority)
        var tenantRate = await _context.HourlyRates
            .Where(r => r.TenantId == persona.TenantId
                && r.GroupId == null
                && r.PersonaId == null
                && r.EmployeeCategoryId == null
                && r.RateType == rateType
                && r.IsActive
                && !r.Archived
                && r.EffectiveFrom <= workDate
                && (r.EffectiveTo == null || r.EffectiveTo >= workDate))
            .OrderByDescending(r => r.EffectiveFrom)
            .FirstOrDefaultAsync(cancellationToken);

        if (tenantRate != null)
        {
            return new ResolvedHourlyRateDto
            {
                RatePerHour = tenantRate.RatePerHour,
                Currency = tenantRate.Currency,
                RateType = tenantRate.RateType,
                ResolvedFrom = "Tenant",
                SourceRateId = tenantRate.HourlyRateId,
                OvertimeAfterMinutes = tenantRate.OvertimeAfterMinutes,
                OvertimeMultiplier = tenantRate.OvertimeMultiplier
            };
        }

        return null; // No rate configured
    }

    public async Task<EarningsCalculationResult> CalculateEarningsAsync(
        Guid dailyAttendanceSummaryId,
        CancellationToken cancellationToken = default)
    {
        var summary = await _context.DailyAttendanceSummaries
            .FirstOrDefaultAsync(d => d.DailyAttendanceSummaryId == dailyAttendanceSummaryId, cancellationToken);

        if (summary == null)
        {
            return new EarningsCalculationResult { HasRate = false };
        }

        // For incomplete shifts (check-in but no check-out), calculate elapsed
        // time dynamically so the report always shows real-time hours.
        // We use (UtcNow - SyncedAt) to avoid timezone mismatches between
        // the mobile's local Timestamp and the server's UTC clock.
        var minutesWorked = summary.MinutesWorked;
        if (summary.ActualStartTime.HasValue && !summary.ActualEndTime.HasValue)
        {
            var checkIn = await _context.Attendances
                .Where(a => a.PersonaId == summary.PersonaId
                    && a.AttendanceType == AttendanceType.CheckIn
                    && a.SyncedAt != null
                    && !a.Archived)
                .OrderByDescending(a => a.Timestamp)
                .FirstOrDefaultAsync(cancellationToken);

            if (checkIn?.SyncedAt != null
                && (DateTime.UtcNow - checkIn.SyncedAt.Value).TotalHours < 24)
            {
                minutesWorked = Math.Max(0, (int)(DateTime.UtcNow - checkIn.SyncedAt.Value).TotalMinutes);
            }
        }

        // 1. Resolve base regular rate
        var regularRate = await ResolveRateAsync(summary.PersonaId, summary.WorkDate, RateType.Regular, cancellationToken);
        if (regularRate == null)
        {
            return new EarningsCalculationResult { HasRate = false };
        }

        // 2. Get shift rate multiplier from snapshot (historical integrity)
        decimal shiftMultiplier = summary.SnapshotRateMultiplier;

        // 3. Use tolerance-based breakdown from DailyAttendanceSummary
        int regularMinutes = summary.MinutesRegular > 0 ? summary.MinutesRegular : minutesWorked;
        int overtimeMinutes = summary.OvertimeApproved ? summary.MinutesOvertimeApproved : 0;
        decimal overtimeMultiplier = regularRate.OvertimeMultiplier ?? 1.5m;

        // 4. Calculate effective rates with multiplicative stacking
        var effectiveRegularRate = regularRate.RatePerHour * shiftMultiplier;
        var effectiveOvertimeRate = regularRate.RatePerHour * shiftMultiplier * overtimeMultiplier;

        // 5. Calculate earnings
        var regEarnings = (regularMinutes / 60m) * effectiveRegularRate;
        var otEarnings = (overtimeMinutes / 60m) * effectiveOvertimeRate;

        return new EarningsCalculationResult
        {
            RegularMinutes = regularMinutes,
            OvertimeMinutes = overtimeMinutes,
            RegularEarnings = Math.Round(regEarnings, 2),
            OvertimeEarnings = Math.Round(otEarnings, 2),
            TotalEarnings = Math.Round(regEarnings + otEarnings, 2),
            Currency = regularRate.Currency,
            ResolvedFrom = regularRate.ResolvedFrom,
            HasRate = true,
            ShiftRateMultiplier = shiftMultiplier,
            EffectiveRegularRate = effectiveRegularRate,
            EffectiveOvertimeRate = overtimeMinutes > 0 ? effectiveOvertimeRate : 0
        };
    }

    public async Task<PeriodEarningsResult> CalculatePeriodEarningsAsync(
        Guid personaId,
        DateOnly startDate,
        DateOnly endDate,
        CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Calculating period earnings for Persona {PersonaId} from {StartDate} to {EndDate}",
            typeof(EarningsCalculationService), personaId, startDate, endDate);

        var summaries = await _context.DailyAttendanceSummaries
            .Where(d => d.PersonaId == personaId
                && d.WorkDate >= startDate
                && d.WorkDate <= endDate)
            .OrderBy(d => d.WorkDate)
            .ToListAsync(cancellationToken);

        var dailyBreakdown = new List<DailyEarningsBreakdown>();
        decimal totalRegular = 0, totalOvertime = 0;
        int totalMinutes = 0, totalOT = 0;
        string currency = "ARS";

        foreach (var summary in summaries)
        {
            var earnings = await CalculateEarningsAsync(summary.DailyAttendanceSummaryId, cancellationToken);
            // Use the minutes from earnings (which may be dynamically calculated
            // for in-progress shifts) instead of the DB-stored value.
            var effectiveMinutes = earnings.RegularMinutes + earnings.OvertimeMinutes;
            dailyBreakdown.Add(new DailyEarningsBreakdown
            {
                WorkDate = summary.WorkDate,
                MinutesWorked = effectiveMinutes,
                OvertimeMinutes = summary.MinutesOvertime,
                Earnings = earnings.TotalEarnings
            });
            totalRegular += earnings.RegularEarnings;
            totalOvertime += earnings.OvertimeEarnings;
            totalMinutes += effectiveMinutes;
            totalOT += summary.MinutesOvertime;
            if (earnings.HasRate)
            {
                currency = earnings.Currency;
            }
        }

        return new PeriodEarningsResult
        {
            PersonaId = personaId,
            StartDate = startDate,
            EndDate = endDate,
            TotalMinutesWorked = totalMinutes,
            TotalOvertimeMinutes = totalOT,
            TotalRegularEarnings = totalRegular,
            TotalOvertimeEarnings = totalOvertime,
            GrandTotalEarnings = totalRegular + totalOvertime,
            Currency = currency,
            DailyBreakdown = dailyBreakdown
        };
    }
}
