using CleanArchitecture.Application.Common.Interfaces;

namespace CleanArchitecture.Infrastructure.Services.Logger;

public class LoggerContextAccessor : ILoggerContextAccessor
{
    private static readonly AsyncLocal<Guid?> _ambientTraceId = new();

    public Guid GetTraceId()
    {
        if (_ambientTraceId.Value.HasValue)
            return _ambientTraceId.Value.Value;

        return Guid.Empty;
    }

    public bool HasTraceId()
    {
        return GetRawTraceId().HasValue;
    }

    public void SetTraceId(Guid traceId)
    {
        _ambientTraceId.Value = traceId;
    }

    private Guid? GetRawTraceId()
    {
        return _ambientTraceId.Value;
    }
}
