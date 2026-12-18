using MediatR;

namespace CleanArchitecture.Application.Attendances.Commands.ApproveAttendance;

public class ApproveAttendanceCommand : IRequest<ApproveAttendanceResult>
{
    public Guid AttendanceId { get; set; }
    public string? Notes { get; set; }
}

public class BulkApproveAttendanceCommand : IRequest<BulkApproveAttendanceResult>
{
    public List<Guid> AttendanceIds { get; set; } = new();
    public string? Notes { get; set; }
}
