using CleanArchitecture.Domain.Enums;

namespace CleanArchitecture.Application.Common.Interfaces;

public interface IAuditLogService
{
    /// <summary>
    /// Crea un log de auditoría basado en el contexto actual de la petición
    /// </summary>
    Task LogAsync(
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
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Crea un log de auditoría con información manual (cuando no hay HttpContext)
    /// </summary>
    Task LogManualAsync(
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
        CancellationToken cancellationToken = default);
}
