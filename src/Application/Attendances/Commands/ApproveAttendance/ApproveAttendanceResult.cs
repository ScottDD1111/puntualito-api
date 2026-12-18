namespace CleanArchitecture.Application.Attendances.Commands.ApproveAttendance;

public class ApproveAttendanceResult
{
    public bool IsSuccess { get; set; }
    public string Message { get; set; } = string.Empty;
    public Guid AttendanceId { get; set; }

    public static ApproveAttendanceResult Success(Guid attendanceId) => new()
    {
        IsSuccess = true,
        Message = "Asistencia aprobada exitosamente",
        AttendanceId = attendanceId
    };

    public static ApproveAttendanceResult Failure(string message) => new()
    {
        IsSuccess = false,
        Message = message
    };
}

public class BulkApproveAttendanceResult
{
    public bool IsSuccess { get; set; }
    public string Message { get; set; } = string.Empty;
    public int ApprovedCount { get; set; }
    public int FailedCount { get; set; }
    public List<Guid> ApprovedIds { get; set; } = new();
    public List<string> Errors { get; set; } = new();
}
