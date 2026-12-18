using CleanArchitecture.Application.Attendances.Commands.MarkAttendance;
using CleanArchitecture.Application.Attendances.Dtos;

namespace CleanArchitecture.Application.Common.Interfaces;

public interface IAttendanceValidationService
{
    Task<ValidationResultDto> ValidateDuplicateAsync(MarkAttendanceCommand request, CancellationToken cancellationToken);
    Task<ValidationResultDto> ValidateScheduleAsync(MarkAttendanceCommand request, CancellationToken cancellationToken);
    Task<GeoValidationResult> ValidateGeolocationAsync(
        Guid tenantId, Guid groupId,
        decimal geoLat, decimal geoLng, decimal geoAccuracy,
        CancellationToken cancellationToken);
}
