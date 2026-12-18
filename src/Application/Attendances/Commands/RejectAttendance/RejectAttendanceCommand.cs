using MediatR;

namespace CleanArchitecture.Application.Attendances.Commands.RejectAttendance;

public class RejectAttendanceCommand : IRequest<RejectAttendanceResult>
{
    public Guid AttendanceId { get; set; }
    public string? Reason { get; set; }
}
