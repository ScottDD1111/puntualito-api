namespace CleanArchitecture.Application.Attendances.Commands.RejectAttendance;

public class RejectAttendanceResult
{
    public bool IsSuccess { get; set; }
    public string Message { get; set; } = string.Empty;
    public Guid AttendanceId { get; set; }

    public static RejectAttendanceResult Success(Guid attendanceId) => new()
    {
        IsSuccess = true,
        Message = "Asistencia rechazada",
        AttendanceId = attendanceId
    };

    public static RejectAttendanceResult Failure(string message) => new()
    {
        IsSuccess = false,
        Message = message
    };
}
