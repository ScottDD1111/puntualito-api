using CleanArchitecture.Domain.Enums;

namespace CleanArchitecture.Application.Attendances.Commands.MarkAttendance;

public class ValidationResultDto
{
    public AttendanceValidationType ValidationType { get; set; }
    public bool IsValid { get; set; }
    public string Message { get; set; } = string.Empty;
    public decimal? Score { get; set; }
    public string? Details { get; set; }
}
