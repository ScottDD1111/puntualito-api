using CleanArchitecture.Domain.Entities;

namespace CleanArchitecture.Application.Common.Interfaces;

public interface IDailyAttendanceService
{
    /// <summary>
    /// Updates or creates daily summary when attendance is marked.
    /// Called after successful attendance marking.
    /// </summary>
    Task<DailyAttendanceSummary> UpdateDailySummaryAsync(
        Guid personId,
        DateOnly workDate,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Recalculates summary based on all attendance records for the day.
    /// </summary>
    Task<DailyAttendanceSummary> RecalculateSummaryAsync(
        Guid personId,
        DateOnly workDate,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Batch job: Generate/update summaries for all persons in tenant for a date.
    /// Returns the number of summaries created/updated.
    /// </summary>
    Task<int> GenerateDailySummariesAsync(
        Guid tenantId,
        DateOnly workDate,
        CancellationToken cancellationToken = default);
}
