using System.Text.Json;
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Domain.Constants;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Enums;
using CleanArchitecture.Infrastructure.Data;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CleanArchitecture.Infrastructure.Services;

public class AuditLogService : IAuditLogService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly ITenantContextService _tenantContext;
    private readonly IUser _currentUser;

    /// <summary>
    /// Recibe una fabrica de scopes y NO el IApplicationDbContext del request, a proposito.
    ///
    /// POR QUE: la auditoria se guardaba con el MISMO DbContext scoped que usa el handler, y
    /// AuditLoggingBehaviour la llama desde un finally, o sea tambien cuando el handler fallo.
    /// Si el handler alcanzo a modificar entidades antes de reventar, seguian trackeadas, y este
    /// SaveChanges las commiteaba igual: un command que FALLO terminaba persistiendo cambios
    /// parciales. Escribir en un contexto propio desacopla la auditoria de la transaccion del
    /// negocio, que es lo que siempre se quiso.
    ///
    /// La dependencia al contexto compartido se saca ENTERA, no se deja sin usar: mientras el
    /// campo exista, cualquiera lo vuelve a usar y el bug regresa por la otra puerta.
    /// </summary>
    public AuditLogService(
        IServiceScopeFactory scopeFactory,
        IHttpContextAccessor httpContextAccessor,
        ITenantContextService tenantContext,
        IUser currentUser)
    {
        _scopeFactory = scopeFactory;
        _httpContextAccessor = httpContextAccessor;
        _tenantContext = tenantContext;
        _currentUser = currentUser;
    }

    /// <summary>
    /// Inserta la fila en su propio DbContext y su propia transaccion.
    /// </summary>
    private async Task GuardarAsync(AuditLog auditLog)
    {
        await using var scope = _scopeFactory.CreateAsyncScope();
        var contexto = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        contexto.AuditLogs.Add(auditLog);

        // CancellationToken.None a proposito: esto corre en un finally, y el token del request
        // puede venir YA cancelado (el cliente corto, o el handler fallo justo por cancelacion).
        // Pasarselo haria que se perdiera la auditoria exactamente en el camino de error, que son
        // las filas que mas importan. La fila ya esta armada entera; el insert es corto.
        await contexto.SaveChangesAsync(CancellationToken.None);
    }

    public async Task LogAsync(
        string action,
        string entityType,
        LogLevel logLevel = LogLevel.Info,
        EventType eventType = EventType.Business,
        bool success = true,
        Guid? entityId = null,
        Guid? personId = null,
        object? oldValues = null,
        object? newValues = null,
        object? additionalData = null,
        int? durationMs = null,
        CancellationToken cancellationToken = default)
    {
        var httpContext = _httpContextAccessor.HttpContext;
        if (httpContext == null)
        {
            return;
        }

        var tenantId = _tenantContext.GetTenantId();

        // Tenant SYSTEM para los logs sin empresa. Tambien cuando viene Guid.Empty: no existe
        // ninguna fila en Tenants con ese id y AuditLog.TenantId es FK con Restrict, asi que
        // insertarlo tiraria violacion de clave foranea y se perderia la auditoria en silencio.
        if (!tenantId.HasValue || tenantId.Value == Guid.Empty)
        {
            tenantId = SystemTenants.SystemTenantId;
        }

        var userId = _currentUser.PersonaId != null ? Guid.Parse(_currentUser.PersonaId) : (Guid?)null;
        var ipAddress = GetClientIpAddress(httpContext);
        var userAgent = httpContext.Request.Headers["User-Agent"].ToString();

        var auditLog = new AuditLog
        {
            LogId = Guid.NewGuid(),
            TenantId = tenantId.Value, // Ahora tenantId siempre tiene valor (puede ser Guid.Empty)
            PersonaId = personId ?? userId,
            Action = action,
            EntityType = entityType,
            EntityId = entityId,
            LogLevel = logLevel,
            EventType = eventType,
            Success = success,
            DurationMs = durationMs,
            OldValues = oldValues != null ? JsonSerializer.Serialize(oldValues) : null,
            NewValues = newValues != null ? JsonSerializer.Serialize(newValues) : null,
            AdditionalData = additionalData != null ? JsonSerializer.Serialize(additionalData) : null,
            IpAddress = ipAddress,
            UserAgent = userAgent,
            Timestamp = DateTime.UtcNow
        };

        await GuardarAsync(auditLog);
    }

    public async Task LogManualAsync(
        Guid tenantId,
        Guid? userId,
        string action,
        string entityType,
        string ipAddress,
        LogLevel logLevel = LogLevel.Info,
        EventType eventType = EventType.Business,
        bool success = true,
        Guid? entityId = null,
        Guid? personId = null,
        object? oldValues = null,
        object? newValues = null,
        object? additionalData = null,
        string? userAgent = null,
        int? durationMs = null,
        CancellationToken cancellationToken = default)
    {
        var auditLog = new AuditLog
        {
            LogId = Guid.NewGuid(),
            TenantId = tenantId,
            PersonaId = personId ?? userId,
            Action = action,
            EntityType = entityType,
            EntityId = entityId,
            LogLevel = logLevel,
            EventType = eventType,
            Success = success,
            DurationMs = durationMs,
            OldValues = oldValues != null ? JsonSerializer.Serialize(oldValues) : null,
            NewValues = newValues != null ? JsonSerializer.Serialize(newValues) : null,
            AdditionalData = additionalData != null ? JsonSerializer.Serialize(additionalData) : null,
            IpAddress = ipAddress,
            UserAgent = userAgent,
            Timestamp = DateTime.UtcNow
        };

        await GuardarAsync(auditLog);
    }

    private string GetClientIpAddress(HttpContext httpContext)
    {
        // Intenta obtener la IP real del cliente considerando proxies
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
