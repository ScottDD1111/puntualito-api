namespace CleanArchitecture.Application.Common.Interfaces;

public interface IScheduleResolutionService
{
    /// <summary>
    /// Resolves the active schedule for a person on a specific date.
    /// Priority: Persona assignment > Group assignment (then by Priority field, lower = higher priority)
    /// </summary>
    Task<ResolvedScheduleDto?> ResolveScheduleAsync(
        Guid personId,
        DateOnly date,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Batch resolve schedules for multiple persons (dashboard optimization)
    /// </summary>
    Task<Dictionary<Guid, ResolvedScheduleDto?>> ResolveSchedulesBatchAsync(
        IEnumerable<Guid> personIds,
        DateOnly date,
        CancellationToken cancellationToken = default);
}

public class ResolvedScheduleDto
{
    public Guid ShiftTemplateId { get; set; }
    public string ShiftName { get; set; } = string.Empty;
    public string ShiftCode { get; set; } = string.Empty;
    public TimeOnly ExpectedStartTime { get; set; }
    public TimeOnly ExpectedEndTime { get; set; }
    public int ExitToleranceMinutes { get; set; }
    public int EntryToleranceMinutes { get; set; }
    public bool IsFlexible { get; set; }
    public decimal? MinHoursRequired { get; set; }
    public int BreakMinutes { get; set; }
    public decimal RateMultiplier { get; set; } = 1.0m;
    public bool CrossesMidnight => ExpectedEndTime < ExpectedStartTime;
    public string ResolutionSource { get; set; } = string.Empty; // "PERSON" or "GROUP"
    public Guid SourceAssignmentId { get; set; }
}
