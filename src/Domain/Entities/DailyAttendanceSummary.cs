using CleanArchitecture.Domain.Common;

namespace CleanArchitecture.Domain.Entities;

public class DailyAttendanceSummary : BaseAuditableEntity
{
    public Guid DailyAttendanceSummaryId { get; set; }
    public Guid TenantId { get; set; }
    public Guid PersonaId { get; set; }
    public DateOnly WorkDate { get; set; }

    // Expected schedule (resolved)
    public Guid? ResolvedShiftTemplateId { get; set; }
    public TimeOnly? ExpectedStartTime { get; set; }
    public TimeOnly? ExpectedEndTime { get; set; }
    public bool IsScheduledToWork { get; set; }

    // Snapshot de ShiftTemplate al momento del registro
    public int SnapshotEntryToleranceMinutes { get; set; } = 0;
    public int SnapshotExitToleranceMinutes { get; set; } = 0;
    public int SnapshotBreakMinutes { get; set; } = 0;
    public decimal SnapshotRateMultiplier { get; set; } = 1.0m;
    public bool SnapshotIsFlexible { get; set; } = false;
    public decimal SnapshotMinHoursRequired { get; set; } = 0m;
    public bool SnapshotCrossesMidnight { get; set; } = false;

    // Actual attendance (raw clock-in/out)
    public TimeOnly? ActualStartTime { get; set; }
    public TimeOnly? ActualEndTime { get; set; }

    // Snapped times (after tolerance logic)
    public TimeOnly? SnappedStartTime { get; set; }
    public TimeOnly? SnappedEndTime { get; set; }

    // Hours breakdown
    public int MinutesRegular { get; set; } = 0;
    public int MinutesOvertimePre { get; set; } = 0;
    public int MinutesOvertimePost { get; set; } = 0;
    public int MinutesWorked { get; set; } = 0;
    public int MinutesOvertime { get; set; } = 0;

    public int MinutesOvertimePayable { get; set; }
    public int MinutesOvertimeApproved { get; set; }

    // Metrics
    public int MinutesLate { get; set; } = 0;
    public int MinutesEarly { get; set; } = 0;

    // Flags
    public bool IsCheckOutMissing { get; set; } = false;
    public bool WasAbsent { get; set; } = false;
    public bool WasOnTime { get; set; } = false;
    public bool WasLate { get; set; } = false;
    public bool WasExcused { get; set; } = false;

    // Overtime approval
    public bool HasPendingOvertimeApproval { get; set; } = false;
    public bool OvertimeBelowMinimumThreshold { get; set; } = false;
    public bool OvertimeApproved { get; set; } = false;
    public Guid? OvertimeApprovedByPersonaId { get; set; }
    public DateTime? OvertimeApprovedAt { get; set; }
    public string? OvertimeApprovalNotes { get; set; }

    // Resolution tracking
    public string? ResolutionSource { get; set; }
    public Guid? SourceAssignmentId { get; set; }

    // Navigation Properties
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Persona Persona { get; set; } = null!;
    public virtual ShiftTemplate? ResolvedShiftTemplate { get; set; }
}
