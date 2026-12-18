using CleanArchitecture.Application.Common.Interfaces;

namespace CleanArchitecture.Web.Infrastructure;

public class RequestInterceptor(
    RequestDelegate next,
    ILoggerContextAccessor loggerContextAccessor)
{
    public async Task InvokeAsync(HttpContext context)
    {
        loggerContextAccessor.SetTraceId(Guid.NewGuid());
        await next(context);
    }
}
