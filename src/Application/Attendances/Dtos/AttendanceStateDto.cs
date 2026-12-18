using CleanArchitecture.Domain.Enums;

namespace CleanArchitecture.Application.Attendances.Commands.MarkAttendance;

public class AttendanceStateDto
{
    public Guid PersonId { get; set; }
    public AttendanceCurrentState CurrentState { get; set; }
    public DateTime LastUpdate { get; set; }
    public int SessionCount { get; set; }
    public int TotalWorkedMinutes { get; set; }
    public DateTime? LastCheckInTime { get; set; }
    public DateTime? LastCheckOutTime { get; set; }
    public DateOnly WorkDate { get; set; }

    // Schedule validation info
    public bool IsScheduledToWork { get; set; }
    public string ScheduleStatus { get; set; } = "NO_SCHEDULE"; // ON_TIME, LATE, EARLY, NO_SCHEDULE
    public int MinutesLate { get; set; }
    public int MinutesEarly { get; set; }
    public string? ExpectedStartTime { get; set; } // HH:mm format
    public string? ExpectedEndTime { get; set; }   // HH:mm format
    public string? ShiftName { get; set; }
    public string? ShiftCode { get; set; }
}
