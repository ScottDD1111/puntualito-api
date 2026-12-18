using CleanArchitecture.Application.Attendances.Commands.MarkAttendance;

namespace CleanArchitecture.Application.Attendances.Commands.MarkAttendanceSupervisor;

public class AttendanceResult
{
    public bool Succeeded { get; set; }
    public string? ErrorMessage { get; set; }
    public Guid? AttendanceId { get; set; }
    public List<ValidationResultDto> Validations { get; set; } = new();
    public AttendanceStateDto? UpdatedState { get; set; }
    
    public static AttendanceResult Success(Guid attendanceId, List<ValidationResultDto> validations, AttendanceStateDto updatedState)
    {
        return new AttendanceResult
        {
            Succeeded = true,
            AttendanceId = attendanceId,
            Validations = validations,
            UpdatedState = updatedState
        };
    }
    
    public static AttendanceResult Failure(string errorMessage)
    {
        return new AttendanceResult
        {
            Succeeded = false,
            ErrorMessage = errorMessage
        };
    }
}
