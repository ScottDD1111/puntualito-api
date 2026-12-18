using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Domain.Entities;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using CleanArchitecture.Domain.Enums;

namespace CleanArchitecture.Web.Endpoints;

public class ApiKeyManagement : EndpointGroupBase
{
    public override void Map(WebApplication app)
    {
        var group = app.MapGroup(this)
            .RequireAuthorization()
            .RequireFeature(TenantFeature.PublicApi);

        group.MapGet(GetApiKeys, "");
        group.MapPost(CreateApiKey, "");
        group.MapDelete(RevokeApiKey, "{id:guid}");
    }

    // GET /api/api-key-management
    private static async Task<IResult> GetApiKeys(
        HttpContext ctx,
        IApplicationDbContext db)
    {
        try
        {
            var tenantIdClaim = ctx.User.FindFirst("TenantId")?.Value;
            var isSuperAdmin = ctx.User.IsInRole("SUPER_ADMIN") ||
                ctx.User.FindFirst(ClaimTypes.Role)?.Value == "SUPER_ADMIN";

            IQueryable<TenantApiKey> query = db.TenantApiKeys
                .AsNoTracking()
                .Include(k => k.Tenant);

            if (!isSuperAdmin && !string.IsNullOrEmpty(tenantIdClaim) &&
                Guid.TryParse(tenantIdClaim, out var tenantId))
            {
                query = query.Where(k => k.TenantId == tenantId);
            }

            var keys = await query
                .OrderByDescending(k => k.CreatedAt)
                .Select(k => new
                {
                    id = k.TenantApiKeyId,
                    tenantId = k.TenantId,
                    tenantName = k.Tenant.Name,
                    name = k.Name,
                    keyPrefix = k.KeyPrefix,
                    scopes = k.Scopes,
                    isActive = k.IsActive,
                    expiresAt = k.ExpiresAt,
                    allowedIps = k.AllowedIps,
                    lastUsedAt = k.LastUsedAt,
                    lastUsedIp = k.LastUsedIp,
                    createdAt = k.CreatedAt,
                    revokedAt = k.RevokedAt
                })
                .ToListAsync();

            return Results.Ok(new { data = keys });
        }
        catch (Exception ex)
        {
            return Results.BadRequest(new
            {
                title = "Error listing API keys",
                detail = ex.Message,
                status = StatusCodes.Status400BadRequest
            });
        }
    }

    // POST /api/api-key-management
    private static async Task<IResult> CreateApiKey(
        HttpContext ctx,
        IApplicationDbContext db,
        IFeatureFlagService featureFlags,
        [FromBody] CreateApiKeyRequest request)
    {
        try
        {
            // Determine tenant: super admin can specify, regular admin uses own tenant
            Guid tenantId;
            var tenantIdClaim = ctx.User.FindFirst("TenantId")?.Value;
            var isSuperAdmin = ctx.User.IsInRole("SUPER_ADMIN") ||
                ctx.User.FindFirst(ClaimTypes.Role)?.Value == "SUPER_ADMIN";

            if (request.TenantId.HasValue && isSuperAdmin)
            {
                tenantId = request.TenantId.Value;
            }
            else if (!string.IsNullOrEmpty(tenantIdClaim) && Guid.TryParse(tenantIdClaim, out var parsedTenantId))
            {
                tenantId = parsedTenantId;
            }
            else
            {
                return Results.BadRequest(new
                {
                    title = "Missing tenant",
                    detail = "Could not determine tenant for API key creation",
                    status = StatusCodes.Status400BadRequest
                });
            }

            // No emitir una key con scopes de features que la empresa no tiene.
            //
            // Sin esto, el gate recien actuaria en runtime: el integrador firma la
            // integracion, escribe el codigo y se entera meses despues de que /labor-costs
            // le devuelve 403. Mejor rechazar la key en el momento de crearla.
            //
            // Solo se validan los scopes especificos. "read:all" se permite: es un
            // permiso amplio y rechazarlo entero porque una sub-feature esta apagada seria
            // excesivo. El gate de cada endpoint sigue cubriendo ese caso en runtime.
            var scopeFeatures = new Dictionary<string, TenantFeature>
            {
                ["read:earnings"] = TenantFeature.LaborCosts,
                ["read:devices"] = TenantFeature.BiometricDevices
            };

            foreach (var (scope, feature) in scopeFeatures)
            {
                if (request.Scopes?.Contains(scope) != true)
                {
                    continue;
                }

                if (!await featureFlags.IsEnabledAsync(tenantId, feature))
                {
                    return Results.Json(new
                    {
                        error = new
                        {
                            code = "FEATURE_DISABLED",
                            message = $"Cannot grant the {scope} scope: the required feature " +
                                      "is not enabled for this organization"
                        }
                    }, statusCode: StatusCodes.Status403Forbidden);
                }
            }

            // Get persona ID from claims
            var personaIdClaim = ctx.User.FindFirst("PersonaId")?.Value;
            if (!Guid.TryParse(personaIdClaim, out var personaId))
            {
                return Results.Unauthorized();
            }

            // Generate the raw key: pk_live_ + 32 hex chars
            var randomBytes = RandomNumberGenerator.GetBytes(32);
            var hexString = Convert.ToHexString(randomBytes).ToLowerInvariant();
            var plaintextKey = $"pk_live_{hexString}";

            // Compute SHA256 hash
            var hashBytes = SHA256.HashData(Encoding.UTF8.GetBytes(plaintextKey));
            var keyHash = Convert.ToHexString(hashBytes).ToLowerInvariant();

            // Store prefix (first 16 chars for display)
            var keyPrefix = plaintextKey[..16];

            var apiKey = new TenantApiKey
            {
                TenantApiKeyId = Guid.NewGuid(),
                TenantId = tenantId,
                KeyHash = keyHash,
                KeyPrefix = keyPrefix,
                Name = request.Name ?? "API Key",
                Scopes = JsonSerializer.Serialize(request.Scopes ?? new List<string> { "read:all" }),
                IsActive = true,
                ExpiresAt = request.ExpiresAt,
                AllowedIps = request.AllowedIps != null && request.AllowedIps.Count > 0
                    ? JsonSerializer.Serialize(request.AllowedIps)
                    : null,
                CreatedAt = DateTime.UtcNow,
                CreatedByPersonaId = personaId
            };

            db.TenantApiKeys.Add(apiKey);
            await db.SaveChangesAsync();

            return Results.Created($"/api/api-key-management/{apiKey.TenantApiKeyId}", new
            {
                id = apiKey.TenantApiKeyId,
                name = apiKey.Name,
                keyPrefix = apiKey.KeyPrefix,
                scopes = request.Scopes,
                expiresAt = apiKey.ExpiresAt,
                createdAt = apiKey.CreatedAt,
                // The plaintext key is shown ONLY HERE, ONCE
                apiKey = plaintextKey,
                warning = "Store this API key securely. It will not be shown again."
            });
        }
        catch (Exception ex)
        {
            return Results.BadRequest(new
            {
                title = "Error creating API key",
                detail = ex.Message,
                status = StatusCodes.Status400BadRequest
            });
        }
    }

    // DELETE /api/api-key-management/{id}
    private static async Task<IResult> RevokeApiKey(
        HttpContext ctx,
        IApplicationDbContext db,
        Guid id)
    {
        try
        {
            var tenantIdClaim = ctx.User.FindFirst("TenantId")?.Value;
            var isSuperAdmin = ctx.User.IsInRole("SUPER_ADMIN") ||
                ctx.User.FindFirst(ClaimTypes.Role)?.Value == "SUPER_ADMIN";
            var personaIdClaim = ctx.User.FindFirst("PersonaId")?.Value;

            var key = await db.TenantApiKeys.FirstOrDefaultAsync(k => k.TenantApiKeyId == id);

            if (key == null)
            {
                return Results.NotFound(new
                {
                    title = "API key not found",
                    detail = $"No API key found with ID {id}",
                    status = StatusCodes.Status404NotFound
                });
            }

            // Verify tenant access (unless super admin)
            if (!isSuperAdmin && !string.IsNullOrEmpty(tenantIdClaim) &&
                Guid.TryParse(tenantIdClaim, out var tenantId) &&
                key.TenantId != tenantId)
            {
                return Results.Forbid();
            }

            key.IsActive = false;
            key.RevokedAt = DateTime.UtcNow;
            if (Guid.TryParse(personaIdClaim, out var revokedByPersonaId))
            {
                key.RevokedByPersonaId = revokedByPersonaId;
            }

            await db.SaveChangesAsync();

            return Results.Ok(new
            {
                success = true,
                message = "API key has been revoked",
                id = key.TenantApiKeyId,
                revokedAt = key.RevokedAt
            });
        }
        catch (Exception ex)
        {
            return Results.BadRequest(new
            {
                title = "Error revoking API key",
                detail = ex.Message,
                status = StatusCodes.Status400BadRequest
            });
        }
    }
}

// Request DTOs
public class CreateApiKeyRequest
{
    public string? Name { get; set; }
    public List<string>? Scopes { get; set; }
    public DateTime? ExpiresAt { get; set; }
    public List<string>? AllowedIps { get; set; }
    public Guid? TenantId { get; set; }
}
