namespace CleanArchitecture.Application.AttendanceSummaries;

public class AttendanceSummaryDto
{
    public Guid DailyAttendanceSummaryId { get; set; }
    public Guid TenantId { get; set; }
    public Guid PersonId { get; set; }
    public string PersonName { get; set; } = string.Empty;
    public string? DocumentNumber { get; set; }
    public string? EmployeeNumber { get; set; }
    public DateOnly WorkDate { get; set; }

    // Expected schedule
    public bool IsScheduledToWork { get; set; }
    public string? ShiftName { get; set; }
    public TimeOnly? ExpectedStartTime { get; set; }
    public TimeOnly? ExpectedEndTime { get; set; }

    // Actual attendance
    public TimeOnly? ActualStartTime { get; set; }
    public TimeOnly? ActualEndTime { get; set; }
    public int MinutesWorked { get; set; }

    // Snapped times (after tolerance logic)
    public TimeOnly? SnappedStartTime { get; set; }
    public TimeOnly? SnappedEndTime { get; set; }

    // Hours breakdown
    public int MinutesRegular { get; set; }
    public int MinutesOvertimePre { get; set; }
    public int MinutesOvertimePost { get; set; }

    // Metrics
    public int MinutesLate { get; set; }
    public int MinutesEarly { get; set; }
    public int MinutesOvertime { get; set; }
    public int MinutesOvertimePayable { get; set; }
    public int MinutesOvertimeApproved { get; set; }

    // Flags
    public bool IsCheckOutMissing { get; set; }
    public bool WasAbsent { get; set; }
    public bool WasOnTime { get; set; }
    public bool WasLate { get; set; }
    public bool WasExcused { get; set; }

    // Overtime approval
    public bool HasPendingOvertimeApproval { get; set; }
    public bool OvertimeBelowMinimumThreshold { get; set; }
    public bool OvertimeApproved { get; set; }
    public Guid? OvertimeApprovedByPersonaId { get; set; }
    public DateTime? OvertimeApprovedAt { get; set; }
    public string? OvertimeApprovalNotes { get; set; }

    public string? ResolutionSource { get; set; }
}

public class AttendanceReportDto
{
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public int TotalPersons { get; set; }
    public int TotalWorkDays { get; set; }
    public int OnTimeCount { get; set; }
    public int LateCount { get; set; }
    public int AbsentCount { get; set; }
    public int ExcusedCount { get; set; }
    public decimal OnTimePercentage { get; set; }
    public decimal LatePercentage { get; set; }
    public decimal AbsentPercentage { get; set; }
    public int TotalMinutesLate { get; set; }
    public int TotalMinutesOvertime { get; set; }
}
