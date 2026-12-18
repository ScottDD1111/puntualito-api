using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CleanArchitecture.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Web.Middleware;

public class ApiKeyAuthMiddleware
{
    private readonly RequestDelegate _next;
    private readonly IServiceScopeFactory _scopeFactory;
    private const string ApiKeyHeaderName = "X-API-Key";

    public ApiKeyAuthMiddleware(RequestDelegate next, IServiceScopeFactory scopeFactory)
    {
        _next = next;
        _scopeFactory = scopeFactory;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        // Only activate for /api/v1/ paths
        if (!context.Request.Path.StartsWithSegments("/api/v1"))
        {
            await _next(context);
            return;
        }

        // Generate request ID
        var requestId = Guid.NewGuid().ToString();
        context.Items["RequestId"] = requestId;

        // Read API key header
        if (!context.Request.Headers.TryGetValue(ApiKeyHeaderName, out var apiKeyValue) ||
            string.IsNullOrWhiteSpace(apiKeyValue))
        {
            await WriteErrorResponse(context, 401, "INVALID_API_KEY",
                "Missing or empty X-API-Key header", requestId);
            return;
        }

        var apiKey = apiKeyValue.ToString();

        // Hash the key with SHA256
        var keyHash = ComputeSha256Hash(apiKey);

        // Look up in database
        using var scope = _scopeFactory.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var tenantApiKey = await dbContext.TenantApiKeys
            .AsNoTracking()
            .Include(k => k.Tenant)
            .FirstOrDefaultAsync(k => k.KeyHash == keyHash);

        if (tenantApiKey == null || !tenantApiKey.IsActive)
        {
            await WriteErrorResponse(context, 401, "INVALID_API_KEY",
                "API key is invalid or has been revoked", requestId);
            return;
        }

        // Check expiration
        if (tenantApiKey.ExpiresAt.HasValue && tenantApiKey.ExpiresAt.Value < DateTime.UtcNow)
        {
            await WriteErrorResponse(context, 401, "EXPIRED_API_KEY",
                "API key has expired", requestId);
            return;
        }

        // Gate de PublicApi. Se lee de tenantApiKey.Tenant, que ya viene por el Include
        // de arriba: no hace falta resolver IFeatureFlagService ni una consulta extra.
        //
        // Va aca y no en los handlers porque cubre las 6 rutas de /api/v1 de una sola vez.
        // El gate por feature de cada endpoint (read:earnings y LaborCosts, por ejemplo)
        // es aparte y vive en el handler.
        if (tenantApiKey.Tenant is null || !tenantApiKey.Tenant.PublicApiEnabled)
        {
            await WriteErrorResponse(context, 403, "FEATURE_DISABLED",
                "The public API is not enabled for this organization", requestId);
            return;
        }

        // Validate IP
        var clientIp = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        if (!string.IsNullOrEmpty(tenantApiKey.AllowedIps))
        {
            var allowedIps = JsonSerializer.Deserialize<List<string>>(tenantApiKey.AllowedIps);
            if (allowedIps != null && allowedIps.Count > 0)
            {
                if (!IsIpAllowed(clientIp, allowedIps))
                {
                    await WriteErrorResponse(context, 403, "IP_NOT_ALLOWED",
                        $"IP address {clientIp} is not allowed for this API key", requestId);
                    return;
                }
            }
        }

        // Set context items for downstream use
        context.Items["ApiKeyTenantId"] = tenantApiKey.TenantId;
        context.Items["ApiKeyScopes"] = tenantApiKey.Scopes;
        context.Items["ApiKeyId"] = tenantApiKey.TenantApiKeyId;

        // Fire-and-forget: update LastUsedAt and LastUsedIp
        var keyId = tenantApiKey.TenantApiKeyId;
        _ = Task.Run(async () =>
        {
            try
            {
                using var updateScope = _scopeFactory.CreateScope();
                var updateDb = updateScope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                var key = await updateDb.TenantApiKeys.FindAsync(keyId);
                if (key != null)
                {
                    key.LastUsedAt = DateTime.UtcNow;
                    key.LastUsedIp = clientIp;
                    await updateDb.SaveChangesAsync();
                }
            }
            catch
            {
                // Silently ignore - this is fire-and-forget telemetry
            }
        });

        await _next(context);
    }

    private static string ComputeSha256Hash(string rawData)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(rawData));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    private static bool IsIpAllowed(string clientIp, List<string> allowedIps)
    {
        if (!IPAddress.TryParse(clientIp, out var clientAddr))
            return false;

        foreach (var entry in allowedIps)
        {
            if (entry.Contains('/'))
            {
                // CIDR notation
                if (IsInCidrRange(clientAddr, entry))
                    return true;
            }
            else
            {
                // Exact IP match
                if (IPAddress.TryParse(entry, out var allowedAddr) &&
                    clientAddr.Equals(allowedAddr))
                    return true;
            }
        }

        return false;
    }

    private static bool IsInCidrRange(IPAddress clientAddr, string cidr)
    {
        var parts = cidr.Split('/');
        if (parts.Length != 2 ||
            !IPAddress.TryParse(parts[0], out var networkAddr) ||
            !int.TryParse(parts[1], out var prefixLength))
            return false;

        var networkBytes = networkAddr.GetAddressBytes();
        var clientBytes = clientAddr.GetAddressBytes();

        if (networkBytes.Length != clientBytes.Length)
            return false;

        var totalBits = networkBytes.Length * 8;
        if (prefixLength < 0 || prefixLength > totalBits)
            return false;

        // Compare bit by bit up to prefixLength
        var fullBytes = prefixLength / 8;
        var remainingBits = prefixLength % 8;

        for (int i = 0; i < fullBytes; i++)
        {
            if (networkBytes[i] != clientBytes[i])
                return false;
        }

        if (remainingBits > 0 && fullBytes < networkBytes.Length)
        {
            var mask = (byte)(0xFF << (8 - remainingBits));
            if ((networkBytes[fullBytes] & mask) != (clientBytes[fullBytes] & mask))
                return false;
        }

        return true;
    }

    private static async Task WriteErrorResponse(HttpContext context, int statusCode,
        string errorCode, string message, string requestId)
    {
        context.Response.StatusCode = statusCode;
        context.Response.ContentType = "application/json";

        var error = new
        {
            error = new
            {
                code = errorCode,
                message = message,
                requestId = requestId
            }
        };

        await context.Response.WriteAsJsonAsync(error);
    }
}
