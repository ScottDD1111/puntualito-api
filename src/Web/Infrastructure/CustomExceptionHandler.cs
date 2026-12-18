using CleanArchitecture.Application.Common.Exceptions;
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Domain.Constants;
using CleanArchitecture.Domain.Enums;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace CleanArchitecture.Web.Infrastructure;

public class CustomExceptionHandler : IExceptionHandler
{
    private readonly Dictionary<Type, Func<HttpContext, Exception, Task>> _exceptionHandlers;
    private readonly IServiceScopeFactory _scopeFactory;

    public CustomExceptionHandler(IServiceScopeFactory scopeFactory)
    {
        _scopeFactory = scopeFactory;

        _exceptionHandlers = new()
        {
            { typeof(ValidationException), HandleValidationException },
            { typeof(FluentValidation.ValidationException), HandleFluentValidationException },
            { typeof(BadHttpRequestException), HandleBadHttpRequestException },
            { typeof(NotFoundException), HandleNotFoundException },
            { typeof(UnauthorizedAccessException), HandleUnauthorizedAccessException },
            { typeof(ForbiddenAccessException), HandleForbiddenAccessException },
            { typeof(FeatureDisabledException), HandleFeatureDisabledException },
            { typeof(SendEmailException), HandleSendEmailException },
        };
    }

    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception,
        CancellationToken cancellationToken)
    {
        var exceptionType = exception.GetType();

        if (_exceptionHandlers.TryGetValue(exceptionType, out var handler))
        {
            await handler.Invoke(httpContext, exception);
            return true;
        }

        await HandleUnknownException(httpContext, exception);
        return true;
    }

    private async Task HandleValidationException(HttpContext httpContext, Exception ex)
    {
        var exception = (ValidationException)ex;

        httpContext.Response.StatusCode = StatusCodes.Status400BadRequest;

        await httpContext.Response.WriteAsJsonAsync(new ValidationProblemDetails(exception.Errors)
        {
            Status = StatusCodes.Status400BadRequest, 
            Type = "https://tools.ietf.org/html/rfc7231#section-6.5.1"
        });
    }

    // 👇 AGREGAR ESTE MÉTODO
    private async Task HandleFluentValidationException(HttpContext httpContext, Exception ex)
    {
        var exception = (FluentValidation.ValidationException)ex;

        httpContext.Response.StatusCode = StatusCodes.Status400BadRequest;

        var errors = exception.Errors
            .GroupBy(e => e.PropertyName)
            .ToDictionary(
                g => g.Key,
                g => g.Select(e => e.ErrorMessage).ToArray()
            );

        await httpContext.Response.WriteAsJsonAsync(new 
        {
            succeeded = false,
            errors = errors,
            message = "Errores de validación",
            type = "https://tools.ietf.org/html/rfc7231#section-6.5.1",
            status = StatusCodes.Status400BadRequest
        });
    }

    private async Task HandleBadHttpRequestException(HttpContext httpContext, Exception ex)
    {
        var exception = (BadHttpRequestException)ex;

        httpContext.Response.StatusCode = StatusCodes.Status400BadRequest;

        await httpContext.Response.WriteAsJsonAsync(new ProblemDetails
        {
            Status = StatusCodes.Status400BadRequest, 
            Title = "Bad Request", 
            Detail = exception.Message
        });
    }

    private async Task HandleNotFoundException(HttpContext httpContext, Exception ex)
    {
        httpContext.Response.StatusCode = StatusCodes.Status404NotFound;

        await httpContext.Response.WriteAsJsonAsync(new ProblemDetails()
        {
            Status = StatusCodes.Status404NotFound,
            Type = "https://tools.ietf.org/html/rfc7231#section-6.5.4",
            Title = "The specified resource was not found.",
            Detail = ex.Message
        });
    }

    private async Task HandleUnauthorizedAccessException(HttpContext httpContext, Exception ex)
    {
        httpContext.Response.StatusCode = StatusCodes.Status401Unauthorized;

        await httpContext.Response.WriteAsJsonAsync(new ProblemDetails
        {
            Status = StatusCodes.Status401Unauthorized,
            Title = "Unauthorized",
            Type = "https://tools.ietf.org/html/rfc7235#section-3.1"
        });
    }

    private async Task HandleForbiddenAccessException(HttpContext httpContext, Exception ex)
    {
        httpContext.Response.StatusCode = StatusCodes.Status403Forbidden;

        await httpContext.Response.WriteAsJsonAsync(new ProblemDetails
        {
            Status = StatusCodes.Status403Forbidden,
            Title = "Forbidden",
            Type = "https://tools.ietf.org/html/rfc7231#section-6.5.3"
        });
    }

    // Nota: la forma de la respuesta NO es ProblemDetails como las de arriba, sino
    // { error: { code, message } }, que es la misma que usa la API publica. Esta fijada en
    // la seccion 9 del contrato de feature flags: el cliente tiene que poder distinguir
    // "tu empresa no contrato esto" de un 403 por permisos, y para eso necesita un code.
    private async Task HandleFeatureDisabledException(HttpContext httpContext, Exception ex)
    {
        var exception = (FeatureDisabledException)ex;

        httpContext.Response.StatusCode = StatusCodes.Status403Forbidden;

        await httpContext.Response.WriteAsJsonAsync(new
        {
            error = new
            {
                code = "FEATURE_DISABLED",
                message = exception.Message
            }
        });
    }

    private async Task HandleSendEmailException(HttpContext httpContext, Exception ex)
    {
        httpContext.Response.StatusCode = StatusCodes.Status500InternalServerError;
        var exception = (SendEmailException)ex;
        await httpContext.Response.WriteAsJsonAsync(new ProblemDetails
        {
            Status = StatusCodes.Status500InternalServerError, 
            Title = "Email Error", 
            Detail = exception.Message
        });
    }

    private async Task HandleUnknownException(HttpContext httpContext, Exception ex)
    {
        // Intentar auditar el error si hay contexto de tenant
        await TryLogErrorAsync(httpContext, ex);

        httpContext.Response.StatusCode = StatusCodes.Status500InternalServerError;

        await httpContext.Response.WriteAsJsonAsync(new
        {
            success = false,
            status = StatusCodes.Status500InternalServerError,
            title = "Server Error",
            message = ex.Message,
            innerError = ex.InnerException?.Message,
            exceptionType = ex.GetType().Name,
            path = httpContext.Request.Path.Value,
            method = httpContext.Request.Method,
            timestamp = DateTime.UtcNow
        });
    }

    private async Task TryLogErrorAsync(HttpContext httpContext, Exception ex)
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var tenantContext = scope.ServiceProvider.GetRequiredService<ITenantContextService>();
            var auditLogService = scope.ServiceProvider.GetRequiredService<IAuditLogService>();

            // Obtener tenant o usar SYSTEM si no hay contexto
            var tenantId = tenantContext.GetTenantId() ?? SystemTenants.SystemTenantId;

            await auditLogService.LogManualAsync(
                tenantId: tenantId,
                userId: null,
                action: "UNHANDLED_ERROR",
                entityType: "System",
                ipAddress: GetClientIpAddress(httpContext),
                logLevel: Domain.Enums.LogLevel.Error,
                eventType: EventType.System,
                success: false,
                additionalData: new
                {
                    path = httpContext.Request.Path.Value,
                    method = httpContext.Request.Method,
                    exceptionType = ex.GetType().Name,
                    message = ex.Message,
                    innerMessage = ex.InnerException?.Message,
                    stackTrace = ex.StackTrace
                },
                userAgent: httpContext.Request.Headers["User-Agent"].ToString());
        }
        catch
        {
            // Si falla el logging, no interrumpir la respuesta al cliente
        }
    }

    private static string GetClientIpAddress(HttpContext httpContext)
    {
        var ipAddress = httpContext.Request.Headers["X-Forwarded-For"].FirstOrDefault();

        if (string.IsNullOrEmpty(ipAddress))
        {
            ipAddress = httpContext.Request.Headers["X-Real-IP"].FirstOrDefault();
        }

        if (string.IsNullOrEmpty(ipAddress))
        {
            ipAddress = httpContext.Connection.RemoteIpAddress?.ToString();
        }

        return ipAddress ?? "Unknown";
    }
}
