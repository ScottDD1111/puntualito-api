using CleanArchitecture.Application.Attendances.Commands.MarkAttendance;
using CleanArchitecture.Domain.Enums;

public record MarkAttendanceCommand : IRequest<AttendanceResult>
{
    public Guid PersonId { get; init; }
    public AttendanceType AttendanceType { get; init; }
    public DateTime Timestamp { get; init; }
    public decimal GeoLat { get; init; }
    public decimal GeoLng { get; init; }
    public decimal? GeoAccuracy { get; init; }
    public required string PhysicalDeviceId { get; init; }
    public AuthenticationMethod AuthenticationMethod { get; init; } // 🆕 AGREGADO
}
