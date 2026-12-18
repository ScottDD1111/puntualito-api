// Infrastructure/Middleware/TenantMiddleware.cs
using CleanArchitecture.Application.Common.Interfaces;
using Microsoft.AspNetCore.Http;

namespace CleanArchitecture.Infrastructure.Middleware;

public class TenantMiddleware
{
    private readonly RequestDelegate _next;

    public TenantMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context, ITenantContextService tenantContext)
    {
        // Leer el claim TenantId del JWT
        var tenantIdClaim = context.User?.FindFirst("TenantId")?.Value;

        if (!string.IsNullOrEmpty(tenantIdClaim) && Guid.TryParse(tenantIdClaim, out var tenantId))
        {
            tenantContext.SetTenantId(tenantId);
        }

        await _next(context);
    }
}
