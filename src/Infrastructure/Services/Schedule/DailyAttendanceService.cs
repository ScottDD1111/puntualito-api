using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Enums;
using CleanArchitecture.Domain.Helpers;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Infrastructure.Services.Schedule;

public class DailyAttendanceService : IDailyAttendanceService
{
    private readonly IApplicationDbContext _context;
    private readonly IScheduleResolutionService _scheduleService;
    private readonly IAppLogger _logger;

    public DailyAttendanceService(
        IApplicationDbContext context,
        IScheduleResolutionService scheduleService,
        IAppLogger logger)
    {
        _context = context;
        _scheduleService = scheduleService;
        _logger = logger;
    }

    public async Task<DailyAttendanceSummary> UpdateDailySummaryAsync(
        Guid personId,
        DateOnly workDate,
        CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Updating daily summary for Persona {PersonId} on {Date}",
            typeof(DailyAttendanceService), personId, workDate);

        return await RecalculateSummaryAsync(personId, workDate, cancellationToken);
    }

    public async Task<DailyAttendanceSummary> RecalculateSummaryAsync(
        Guid personId,
        DateOnly workDate,
        CancellationToken cancellationToken = default)
    {
        // Get or create the summary (include ShiftTemplate for response)
        var summary = await _context.DailyAttendanceSummaries
            .Include(d => d.ResolvedShiftTemplate)
            .FirstOrDefaultAsync(d => d.PersonaId == personId && d.WorkDate == workDate, cancellationToken);

        // Get the person to get the TenantId
        var person = await _context.Personas
            .Where(p => p.PersonaId == personId)
            .Select(p => new { p.TenantId })
            .FirstOrDefaultAsync(cancellationToken);

        // Get tenant's overtime policy and timezone
        var overtimeAutoApproveThreshold = 0;
        var overtimeEnabled = true;
        var overtimeRoundingMinutes = 1;
        var overtimeRoundingMode = OvertimeRoundingMode.Floor;
        var overtimeMinimumMinutes = 0;
        var overtimeRequiresApproval = true;
        var overtimePaymentMode = OvertimePaymentMode.RequiresApproval;
        var tenantTimezone = "UTC";
        if (person?.TenantId != null)
        {
            var tenantPolicy = await _context.Tenants
                .Where(t => t.TenantId == person.TenantId)
                .Select(t => new
                {
                    t.OvertimeAutoApproveThresholdMinutes,
                    t.OvertimeEnabled,
                    t.OvertimeRoundingMinutes,
                    t.OvertimeRoundingMode,
                    t.OvertimeMinimumMinutes,
                    t.OvertimeRequiresApproval,
                    t.OvertimePaymentMode,
                    t.Timezone
                })
                .FirstOrDefaultAsync(cancellationToken);

            if (tenantPolicy != null)
            {
                overtimeAutoApproveThreshold = tenantPolicy.OvertimeAutoApproveThresholdMinutes;
                overtimeEnabled = tenantPolicy.OvertimeEnabled;
                overtimeRoundingMinutes = tenantPolicy.OvertimeRoundingMinutes;
                overtimeRoundingMode = tenantPolicy.OvertimeRoundingMode;
                overtimeMinimumMinutes = tenantPolicy.OvertimeMinimumMinutes;
                overtimeRequiresApproval = tenantPolicy.OvertimeRequiresApproval;
                overtimePaymentMode = tenantPolicy.OvertimePaymentMode;
                tenantTimezone = tenantPolicy.Timezone ?? "UTC";
            }
        }

        if (person == null)
        {
            throw new InvalidOperationException($"Person {personId} not found");
        }

        if (summary == null)
        {
            summary = new DailyAttendanceSummary
            {
                DailyAttendanceSummaryId = Guid.NewGuid(),
                PersonaId = personId,
                TenantId = person.TenantId ?? throw new InvalidOperationException($"Person {personId} has no TenantId"),
                WorkDate = workDate
            };
            _context.DailyAttendanceSummaries.Add(summary);
        }

        // Resolve the schedule for this person and date
        var resolvedSchedule = await _scheduleService.ResolveScheduleAsync(personId, workDate, cancellationToken);

        if (resolvedSchedule != null)
        {
            summary.IsScheduledToWork = true;
            summary.ResolvedShiftTemplateId = resolvedSchedule.ShiftTemplateId;
            summary.ExpectedStartTime = resolvedSchedule.ExpectedStartTime;
            summary.ExpectedEndTime = resolvedSchedule.ExpectedEndTime;
            summary.ResolutionSource = resolvedSchedule.ResolutionSource;
            summary.SourceAssignmentId = resolvedSchedule.SourceAssignmentId;

            // Snapshot ShiftTemplate values for historical integrity
            summary.SnapshotExitToleranceMinutes = resolvedSchedule.ExitToleranceMinutes;
            summary.SnapshotEntryToleranceMinutes = resolvedSchedule.EntryToleranceMinutes;
            summary.SnapshotBreakMinutes = resolvedSchedule.BreakMinutes;
            summary.SnapshotRateMultiplier = resolvedSchedule.RateMultiplier;
            summary.SnapshotIsFlexible = resolvedSchedule.IsFlexible;
            summary.SnapshotMinHoursRequired = resolvedSchedule.MinHoursRequired ?? 0m;
            summary.SnapshotCrossesMidnight = resolvedSchedule.CrossesMidnight;
        }
        else
        {
            summary.IsScheduledToWork = false;
            summary.ResolvedShiftTemplateId = null;
            summary.ExpectedStartTime = null;
            summary.ExpectedEndTime = null;
            summary.ResolutionSource = "NONE";
            summary.SourceAssignmentId = null;

            summary.SnapshotExitToleranceMinutes = 0;
            summary.SnapshotEntryToleranceMinutes = 0;
            summary.SnapshotBreakMinutes = 0;
            summary.SnapshotRateMultiplier = 1.0m;
            summary.SnapshotIsFlexible = false;
            summary.SnapshotMinHoursRequired = 0m;
            summary.SnapshotCrossesMidnight = false;
        }

        // Get all attendance records for this person on this date
        // Only include valid statuses (Synced, Approved), exclude PendingApproval, Rejected, Cancelled
        // ACA SALEN LAS HORAS QUE LA EMPRESA PAGA, asi que la conversion de zona pasa por el
        // helper igual que en los cuatro caminos de marcaje. Antes este servicio tenia sus
        // propias cinco conversiones: los handlers decidian el turno y el workDate con el
        // helper, le pasaban ese workDate aca, y aca se volvia a convertir con codigo distinto.
        // Dos implementaciones de la misma regla, y la que decide el sueldo era la de aca.
        //
        // Y la vieja usaba FindSystemTimeZoneById, que LANZA con una zona mal escrita: una
        // marca con la zona rota entraba igual (el helper degrada a UTC) pero el calculo del
        // resumen moria con un 500. O sea que la marca quedaba guardada y sin resumen.
        var (localStart, localEnd) = ShiftTimeHelper.GetAttendanceQueryRange(workDate, summary.SnapshotCrossesMidnight);

        var utcQueryStart = HoraLocalDelTenant.AUtc(localStart, tenantTimezone, out var zonaValida);
        var utcQueryEnd = HoraLocalDelTenant.AUtc(localEnd, tenantTimezone, out _);

        if (!zonaValida)
        {
            // Mismo aviso que dan los handlers de marcaje. No se interrumpe el calculo: un
            // resumen en UTC es peor que uno bien, pero mucho mejor que ninguno.
            _logger.LogWarning(
                "Tenant {TenantId} tiene la zona horaria '{Timezone}' sin reconocer; las horas de {WorkDate} se calculan en UTC",
                typeof(DailyAttendanceService),
                person?.TenantId?.ToString() ?? "(sin tenant)",
                tenantTimezone ?? "(vacía)",
                workDate);
        }
        var validStatuses = new[] { AttendanceStatus.Synced, AttendanceStatus.Approved };

        var attendances = await _context.Attendances
            .Where(a => a.PersonaId == personId &&
                       a.Timestamp >= utcQueryStart &&
                       a.Timestamp <= utcQueryEnd &&
                       validStatuses.Contains(a.Status) &&
                       !a.Archived)
            .OrderBy(a => a.Timestamp)
            .ToListAsync(cancellationToken);

        // Calculate actual times
        var checkIns = attendances.Where(a => a.AttendanceType == AttendanceType.CheckIn).ToList();
        var checkOuts = attendances.Where(a => a.AttendanceType == AttendanceType.CheckOut).ToList();

        if (checkIns.Any())
        {
            var localCheckIn = HoraLocalDelTenant.Convertir(
                checkIns.First().Timestamp, tenantTimezone, out _);
            summary.ActualStartTime = TimeOnly.FromDateTime(localCheckIn);
        }
        else
        {
            summary.ActualStartTime = null;
        }

        if (checkOuts.Any())
        {
            var localCheckOut = HoraLocalDelTenant.Convertir(
                checkOuts.Last().Timestamp, tenantTimezone, out _);
            summary.ActualEndTime = TimeOnly.FromDateTime(localCheckOut);
        }
        else
        {
            summary.ActualEndTime = null;
        }

        // Calculate hours with tolerance-based snapping and overtime detection
        CalculateMetrics(summary, resolvedSchedule, overtimeEnabled, overtimeRoundingMinutes, overtimeRoundingMode, overtimeMinimumMinutes, overtimeRequiresApproval, overtimeAutoApproveThreshold, overtimePaymentMode);

        await _context.SaveChangesAsync(cancellationToken);

        // Load ShiftTemplate navigation property for response
        if (summary.ResolvedShiftTemplateId.HasValue && summary.ResolvedShiftTemplate == null)
        {
            summary.ResolvedShiftTemplate = await _context.ShiftTemplates
                .FirstOrDefaultAsync(s => s.ShiftTemplateId == summary.ResolvedShiftTemplateId, cancellationToken);
        }

        _logger.LogInformation("Daily summary updated for Persona {PersonId} on {Date}: Late={WasLate}, OnTime={WasOnTime}, Shift={Shift}",
            typeof(DailyAttendanceService), personId, workDate, summary.WasLate, summary.WasOnTime, summary.ResolvedShiftTemplate?.Name ?? "N/A");

        return summary;
    }

    public async Task<int> GenerateDailySummariesAsync(
        Guid tenantId,
        DateOnly workDate,
        CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Generating daily summaries for Tenant {TenantId} on {Date}",
            typeof(DailyAttendanceService), tenantId, workDate);

        // Get all active persons for this tenant
        var personIds = await _context.Personas
            .Where(p => p.TenantId == tenantId && p.IsActive && !p.Archived)
            .Select(p => p.PersonaId)
            .ToListAsync(cancellationToken);

        var count = 0;
        foreach (var personId in personIds)
        {
            try
            {
                await RecalculateSummaryAsync(personId, workDate, cancellationToken);
                count++;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error generating summary for Persona {PersonId}",
                    typeof(DailyAttendanceService), personId);
            }
        }

        _logger.LogInformation("Generated {Count} daily summaries for Tenant {TenantId} on {Date}",
            typeof(DailyAttendanceService), count, tenantId, workDate);

        return count;
    }

    private static void CalculateMetrics(
        DailyAttendanceSummary summary,
        ResolvedScheduleDto? schedule,
        bool overtimeEnabled,
        int overtimeRoundingMinutes,
        OvertimeRoundingMode overtimeRoundingMode,
        int overtimeMinimumMinutes,
        bool overtimeRequiresApproval,
        int overtimeAutoApproveThreshold,
        OvertimePaymentMode overtimePaymentMode)
    {
        // Reset all metrics
        summary.MinutesLate = 0;
        summary.MinutesEarly = 0;
        summary.MinutesOvertime = 0;
        summary.MinutesOvertimePre = 0;
        summary.MinutesOvertimePost = 0;
        summary.MinutesRegular = 0;
        summary.MinutesWorked = 0;
        summary.SnappedStartTime = null;
        summary.SnappedEndTime = null;
        summary.WasAbsent = false;
        summary.WasOnTime = false;
        summary.WasLate = false;
        summary.IsCheckOutMissing = false;

        // Check-in without check-out — compute entry punctuality but no hours/overtime
        if (summary.ActualStartTime.HasValue && !summary.ActualEndTime.HasValue)
        {
            summary.IsCheckOutMissing = true;

            if (summary.IsScheduledToWork && schedule != null)
            {
                var expStart = schedule.ExpectedStartTime;
                var actStart = summary.ActualStartTime.Value;
                var midnight = schedule.CrossesMidnight;
                var tolerance = schedule.EntryToleranceMinutes;
                var winStart = expStart.AddMinutes(-tolerance);
                var winEnd = expStart.AddMinutes(tolerance);

                if (IsWithinWindow(actStart, winStart, winEnd, midnight)
                    || IsBefore(actStart, winStart, midnight))
                {
                    summary.SnappedStartTime = expStart;
                    summary.WasOnTime = true;
                }
                else
                {
                    summary.SnappedStartTime = actStart;
                    summary.WasLate = true;
                    summary.MinutesLate = ShiftTimeHelper.CalculateMinutesBetween(expStart, actStart);
                }
            }
            return;
        }

        // If not scheduled to work
        if (!summary.IsScheduledToWork || schedule == null)
        {
            if (summary.ActualStartTime.HasValue && summary.ActualEndTime.HasValue)
            {
                // Worked but wasn't scheduled — count raw hours minus break
                var rawMinutes = ShiftTimeHelper.CalculateMinutesBetween(
                    summary.ActualStartTime.Value, summary.ActualEndTime.Value);
                summary.MinutesRegular = Math.Max(0, rawMinutes - summary.SnapshotBreakMinutes);
                summary.MinutesWorked = summary.MinutesRegular;
                summary.SnappedStartTime = summary.ActualStartTime;
                summary.SnappedEndTime = summary.ActualEndTime;
                summary.WasOnTime = true;
            }
            return;
        }

        // Scheduled but didn't show up
        if (!summary.ActualStartTime.HasValue)
        {
            summary.WasAbsent = true;
            return;
        }

        // --- Tolerance-based calculation ---
        var expectedStart = schedule.ExpectedStartTime;
        var expectedEnd = schedule.ExpectedEndTime;
        var actualStart = summary.ActualStartTime!.Value;
        var actualEnd = summary.ActualEndTime!.Value;
        var crossesMidnight = schedule.CrossesMidnight;
        var entryTolerance = schedule.EntryToleranceMinutes;
        var exitTolerance = schedule.ExitToleranceMinutes;

        // Entry tolerance window: [expectedStart - entryTolerance, expectedStart + entryTolerance]
        var entryWindowStart = expectedStart.AddMinutes(-entryTolerance);
        var entryWindowEnd = expectedStart.AddMinutes(entryTolerance);

        // Exit tolerance window: [expectedEnd - exitTolerance, expectedEnd + exitTolerance]
        var exitWindowStart = expectedEnd.AddMinutes(-exitTolerance);
        var exitWindowEnd = expectedEnd.AddMinutes(exitTolerance);

        // --- ENTRY: Punctuality (tolerance) ---
        if (IsWithinWindow(actualStart, entryWindowStart, entryWindowEnd, crossesMidnight)
            || IsBefore(actualStart, entryWindowStart, crossesMidnight))
        {
            // Within or before tolerance window → on time, snap to shift start
            summary.SnappedStartTime = expectedStart;
            summary.WasOnTime = true;
            summary.WasLate = false;
        }
        else
        {
            // After tolerance window → LATE
            summary.SnappedStartTime = actualStart;
            summary.WasOnTime = false;
            summary.WasLate = true;
            summary.MinutesLate = ShiftTimeHelper.CalculateMinutesBetween(expectedStart, actualStart);
        }

        // --- ENTRY: Overtime (always from shift boundary, independent of tolerance) ---
        if (IsBefore(actualStart, expectedStart, crossesMidnight))
        {
            summary.MinutesOvertimePre = ShiftTimeHelper.CalculateMinutesBetween(actualStart, expectedStart);
        }
        else
        {
            summary.MinutesOvertimePre = 0;
        }

        // --- EXIT: Punctuality (tolerance) ---
        if (IsWithinWindow(actualEnd, exitWindowStart, exitWindowEnd, crossesMidnight)
            || IsAfter(actualEnd, exitWindowEnd, crossesMidnight))
        {
            // Within or after tolerance window → normal exit, snap to shift end
            summary.SnappedEndTime = expectedEnd;
        }
        else
        {
            // Before tolerance window → early departure
            summary.SnappedEndTime = actualEnd;
            summary.MinutesEarly = ShiftTimeHelper.CalculateMinutesBetween(actualEnd, expectedEnd);
        }

        // --- EXIT: Overtime (always from shift boundary, independent of tolerance) ---
        if (IsAfter(actualEnd, expectedEnd, crossesMidnight))
        {
            summary.MinutesOvertimePost = ShiftTimeHelper.CalculateMinutesBetween(expectedEnd, actualEnd);
        }
        else
        {
            summary.MinutesOvertimePost = 0;
        }

        // --- CALCULATE HOURS ---
        var snappedMinutes = ShiftTimeHelper.CalculateMinutesBetween(
            summary.SnappedStartTime!.Value, summary.SnappedEndTime!.Value);
        summary.MinutesRegular = Math.Max(0, snappedMinutes - summary.SnapshotBreakMinutes);

        summary.MinutesOvertime = summary.MinutesOvertimePre + summary.MinutesOvertimePost;

        // If overtime was already manually approved, respect it and skip policy
        if (summary.OvertimeApproved)
        {
            summary.MinutesOvertimePayable = summary.MinutesOvertimeApproved;
            summary.OvertimeBelowMinimumThreshold = false;
            summary.HasPendingOvertimeApproval = false;
            summary.MinutesWorked = summary.MinutesRegular + summary.MinutesOvertimeApproved;
            return;
        }

        // If overtime was explicitly rejected, respect the rejection
        if (!summary.OvertimeApproved && summary.OvertimeApprovedByPersonaId != null)
        {
            summary.HasPendingOvertimeApproval = false;
            summary.MinutesWorked = summary.MinutesRegular;
            return;
        }

        // Apply overtime policy
        summary.OvertimeBelowMinimumThreshold = false;
        if (!overtimeEnabled || summary.MinutesOvertime == 0)
        {
            summary.MinutesOvertimePayable = 0;
        }
        else
        {
            // Apply minimum threshold
            if (summary.MinutesOvertime < overtimeMinimumMinutes)
            {
                summary.MinutesOvertimePayable = 0;
                summary.OvertimeBelowMinimumThreshold = true;
            }
            else
            {
                // Apply rounding
                summary.MinutesOvertimePayable = ApplyRounding(summary.MinutesOvertime, overtimeRoundingMinutes, overtimeRoundingMode);
            }
        }

        // MinutesWorked = regular (no approved overtime yet)
        summary.MinutesWorked = summary.MinutesRegular;

        // Handle approval logic based on payment mode
        if (summary.MinutesOvertime > 0)
        {
            if (overtimePaymentMode == OvertimePaymentMode.TrackOnly)
            {
                // Track only: no payment, no approval needed
                summary.MinutesOvertimePayable = 0;
                summary.HasPendingOvertimeApproval = false;
            }
            else if (summary.MinutesOvertimePayable > 0 &&
                     (overtimePaymentMode == OvertimePaymentMode.Automatic || !overtimeRequiresApproval))
            {
                // Auto-approve payable overtime
                summary.OvertimeApproved = true;
                summary.HasPendingOvertimeApproval = false;
                summary.OvertimeApprovedAt = DateTime.UtcNow;
                summary.MinutesOvertimeApproved = summary.MinutesOvertimePayable;
                summary.OvertimeApprovalNotes = "Auto-aprobado";
                summary.MinutesWorked = summary.MinutesRegular + summary.MinutesOvertimeApproved;
            }
            else if (summary.MinutesOvertimePayable > 0 && overtimeAutoApproveThreshold > 0 && summary.MinutesOvertimePayable <= overtimeAutoApproveThreshold)
            {
                // Auto-approve within threshold
                summary.OvertimeApproved = true;
                summary.HasPendingOvertimeApproval = false;
                summary.OvertimeApprovedAt = DateTime.UtcNow;
                summary.MinutesOvertimeApproved = summary.MinutesOvertimePayable;
                summary.OvertimeApprovalNotes = $"Auto-aprobado ({summary.MinutesOvertimePayable} min ≤ umbral de {overtimeAutoApproveThreshold} min)";
                summary.MinutesWorked = summary.MinutesRegular + summary.MinutesOvertimeApproved;
            }
            else
            {
                // Mark as pending for manual approval (even if below minimum threshold)
                summary.HasPendingOvertimeApproval = true;
            }
        }
    }

    private static int ApplyRounding(int minutes, int roundingMinutes, OvertimeRoundingMode mode)
    {
        if (roundingMinutes <= 1) return minutes;

        return mode switch
        {
            OvertimeRoundingMode.Floor => (minutes / roundingMinutes) * roundingMinutes,
            OvertimeRoundingMode.Ceiling => ((minutes + roundingMinutes - 1) / roundingMinutes) * roundingMinutes,
            OvertimeRoundingMode.Nearest => ((minutes + (roundingMinutes / 2)) / roundingMinutes) * roundingMinutes,
            _ => minutes
        };
    }

    private static bool IsWithinWindow(TimeOnly time, TimeOnly windowStart, TimeOnly windowEnd, bool crossesMidnight)
    {
        var t = NormalizeForComparison(time, crossesMidnight);
        var s = NormalizeForComparison(windowStart, crossesMidnight);
        var e = NormalizeForComparison(windowEnd, crossesMidnight);
        return t >= s && t <= e;
    }

    private static bool IsBefore(TimeOnly timeA, TimeOnly timeB, bool crossesMidnight)
    {
        return NormalizeForComparison(timeA, crossesMidnight) < NormalizeForComparison(timeB, crossesMidnight);
    }

    /// <summary>
    /// Checks if timeA is before or equal to timeB, handling midnight-crossing shifts.
    /// For non-crossing shifts, direct comparison works. For crossing shifts,
    /// we normalize times relative to the shift start.
    /// </summary>
    private static bool IsBeforeOrEqual(TimeOnly timeA, TimeOnly timeB, bool crossesMidnight)
    {
        if (!crossesMidnight)
            return timeA <= timeB;

        // Normalize to minutes-since-shift-start (treating post-midnight as +24h)
        return NormalizeForComparison(timeA, crossesMidnight) <= NormalizeForComparison(timeB, crossesMidnight);
    }

    private static bool IsAfter(TimeOnly timeA, TimeOnly timeB, bool crossesMidnight)
    {
        if (!crossesMidnight)
            return timeA > timeB;

        return NormalizeForComparison(timeA, crossesMidnight) > NormalizeForComparison(timeB, crossesMidnight);
    }

    /// <summary>
    /// Normalizes a TimeOnly for comparison in midnight-crossing shifts.
    /// Times before noon are treated as "next day" (add 24h) so that
    /// 21:00 < 23:00 < 02:00 < 06:00 works correctly.
    /// </summary>
    private static int NormalizeForComparison(TimeOnly time, bool crossesMidnight)
    {
        var minutes = (int)time.ToTimeSpan().TotalMinutes;
        if (crossesMidnight && minutes < 720) // Before noon = post-midnight
            minutes += 1440; // Add 24h
        return minutes;
    }
}
