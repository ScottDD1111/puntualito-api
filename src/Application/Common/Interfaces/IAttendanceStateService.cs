using CleanArchitecture.Application.Attendances.Commands.MarkAttendance;

namespace CleanArchitecture.Application.Common.Interfaces;

public interface IAttendanceStateService
{
    Task<ValidationResultDto> ValidateStateTransitionAsync(MarkAttendanceCommand request, CancellationToken cancellationToken);
    Task<AttendanceStateDto> UpdatePersonStateAsync(MarkAttendanceCommand request, CancellationToken cancellationToken);
}
