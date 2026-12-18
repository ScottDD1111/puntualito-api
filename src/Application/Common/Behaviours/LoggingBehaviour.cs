using CleanArchitecture.Application.Common.Interfaces;

namespace CleanArchitecture.Application.Common.Behaviours;

public class LoggingBehaviour<TRequest, TResponse>(
    IAppLogger logger) : IPipelineBehavior<TRequest, TResponse> where TRequest : notnull
{
    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        var origin = typeof(TRequest);
        logger.LogDebug("Request Received", origin);
        return await next();
    }
}
