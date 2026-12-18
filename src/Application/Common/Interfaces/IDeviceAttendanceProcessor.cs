namespace CleanArchitecture.Application.Common.Interfaces;

public interface IDeviceAttendanceProcessor
{
    Task ProcessRawLogAsync(Guid deviceRawLogId, CancellationToken ct = default);
}
