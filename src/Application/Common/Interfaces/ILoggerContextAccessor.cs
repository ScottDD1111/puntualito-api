namespace CleanArchitecture.Application.Common.Interfaces;

public interface ILoggerContextAccessor
{
    Guid GetTraceId();
    bool HasTraceId();
    void SetTraceId(Guid traceId);
}
