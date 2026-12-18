using System.Diagnostics;
using System.Reflection;
using CleanArchitecture.Application.Common.Attributes;
using CleanArchitecture.Application.Common.Exceptions;
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Domain.Enums;
using MediatR;
using Microsoft.Extensions.Logging;
using LogLevel = CleanArchitecture.Domain.Enums.LogLevel;

namespace CleanArchitecture.Application.Common.Behaviours;

/// <summary>
/// Behavior que intercepta todos los commands y los registra en AuditLog
/// </summary>
public class AuditLoggingBehaviour<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    private readonly IAuditLogService _auditLogService;
    private readonly ILogger<AuditLoggingBehaviour<TRequest, TResponse>> _logger;

    public AuditLoggingBehaviour(
        IAuditLogService auditLogService,
        ILogger<AuditLoggingBehaviour<TRequest, TResponse>> logger)
    {
        _auditLogService = auditLogService;
        _logger = logger;
    }

    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        var requestType = typeof(TRequest);

        // OJO al tocar los niveles de este archivo: este behavior esta registrado ABIERTO
        // (DependencyInjection.cs), asi que corre en CADA command y CADA query. Tenia seis
        // LogError en caminos normales mas una escritura directa por consola, restos de una
        // depuracion, y con eso la tasa de error en Azure era del 100% permanente: cualquier
        // alerta por error-rate quedaba inutil y un error de verdad era imposible de encontrar.
        // Error se reserva para errores; lo de cada request, o no se loguea, o va en Debug.

        // 1. Verificar si el command tiene [NoAudit]
        if (requestType.GetCustomAttribute<NoAuditAttribute>() != null)
        {
            // Sin log: es una propiedad estatica del tipo, no un evento. Misma linea que el
            // resto de los behaviours, que no loguean sus ramas de "esto no aplica".
            return await next();
        }

        // 2. Solo auditar Commands, no Queries
        var isQuery = requestType.Name.EndsWith("Query", StringComparison.OrdinalIgnoreCase);
        if (isQuery)
        {
            // Sin log: las queries son la mayoria del trafico y saltearlas es lo esperado.
            // Una linea por cada lectura seria el mismo ruido de antes, un escalon mas abajo.
            return await next();
        }

        // 3. El tenant NO se resuelve aca: lo hace AuditLogService, que ya cae al tenant SYSTEM
        // cuando no hay empresa (el caso normal de un SUPER_ADMIN). Antes esto lo calculaba y lo
        // dejaba en una variable que nadie leia, mas un Warning que sonaba en cada accion de
        // super-admin sin que hubiera nada que mirar.

        // 4. Obtener configuración del atributo [Audit] si existe
        var auditAttribute = requestType.GetCustomAttribute<AuditAttribute>();
        var logLevel = auditAttribute?.LogLevel ?? LogLevel.Info;
        var eventType = auditAttribute?.EventType ?? EventType.Business;
        var entityType = auditAttribute?.EntityType ?? ExtractEntityType(requestType);

        // 5. Extraer información del command
        var action = ExtractAction(requestType);
        var entityId = ExtractEntityId(request);
        var personId = ExtractPersonId(request);

        // 6. Iniciar timer para medir duración
        var stopwatch = Stopwatch.StartNew();
        var success = false;
        Exception? exception = null;

        try
        {
            // 7. Ejecutar el command
            var response = await next();

            stopwatch.Stop();
            success = true;

            // 8. Detectar si el Result es un fallo
            if (IsFailureResult(response))
            {
                success = false;
                logLevel = LogLevel.Warning;
            }

            return response;
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            success = false;
            exception = ex;

            // Determinar severidad según tipo de excepción
            logLevel = ex switch
            {
                System.ComponentModel.DataAnnotations.ValidationException => Domain.Enums.LogLevel.Warning,
                UnauthorizedAccessException => LogLevel.Warning,
                ForbiddenAccessException => LogLevel.Warning,
                NotFoundException => LogLevel.Warning,
                _ => LogLevel.Error
            };

            throw; // Re-lanzar la excepción
        }
        finally
        {
            // 9. Guardar el log (siempre, incluso si falló)
            try
            {
                await _auditLogService.LogAsync(
                    action: action,
                    entityType: entityType,
                    logLevel: logLevel,
                    eventType: eventType,
                    success: success,
                    entityId: entityId,
                    personId: personId,
                    // Saneado: el command va entero a AuditLog.NewValues, que se serializa sin
                    // filtro y se devuelve crudo por API. Sin esto ahi quedaban contrasenas en
                    // claro, PINes y la planilla completa. Ver PayloadDeAuditoria.
                    newValues: success ? PayloadDeAuditoria.Sanear(request) : null,
                    additionalData: exception != null ? new { exception.Message, exception.StackTrace } : null,
                    durationMs: (int)stopwatch.ElapsedMilliseconds,
                    cancellationToken: cancellationToken
                );

            }
            catch (Exception logEx)
            {
                _logger.LogError(logEx, "Error al guardar audit log para {CommandName}", requestType.Name);
            }
        }
    }

    private string ExtractAction(Type requestType)
    {
        var name = requestType.Name;

        if (name.EndsWith("Command", StringComparison.OrdinalIgnoreCase))
        {
            name = name.Substring(0, name.Length - "Command".Length);
        }

        return string.Concat(name.Select((x, i) => i > 0 && char.IsUpper(x) ? "_" + x : x.ToString()))
            .ToUpperInvariant();
    }

    private string ExtractEntityType(Type requestType)
    {
        var name = requestType.Name;

        if (name.EndsWith("Command", StringComparison.OrdinalIgnoreCase))
        {
            name = name.Substring(0, name.Length - "Command".Length);
        }

        var prefixes = new[] { "Create", "Update", "Delete", "Mark", "Enroll", "Sync", "Register", "Approve", "Reject", "Login" };
        foreach (var prefix in prefixes)
        {
            if (name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                return name.Substring(prefix.Length);
            }
        }

        return name;
    }

    private Guid? ExtractEntityId(TRequest request)
    {
        var properties = typeof(TRequest).GetProperties();

        var idProperty = properties.FirstOrDefault(p =>
            p.Name.Equals("Id", StringComparison.OrdinalIgnoreCase) && p.PropertyType == typeof(Guid));

        if (idProperty != null)
        {
            return idProperty.GetValue(request) as Guid?;
        }

        var entityIdProperty = properties.FirstOrDefault(p =>
            p.Name.EndsWith("Id", StringComparison.OrdinalIgnoreCase) &&
            p.PropertyType == typeof(Guid));

        return entityIdProperty?.GetValue(request) as Guid?;
    }

    private Guid? ExtractPersonId(TRequest request)
    {
        var property = typeof(TRequest).GetProperty("PersonId");
        if (property != null && property.PropertyType == typeof(Guid))
        {
            return property.GetValue(request) as Guid?;
        }
        return null;
    }

    private bool IsFailureResult(TResponse response)
    {
        if (response == null) return false;

        var responseType = response.GetType();

        // "Success" tambien: es el nombre que usa PersonaLoginResultDto, asi que sin el un login
        // RECHAZADO se auditaba como exitoso. Son justo las filas que mas importan.
        var isSuccessProperty = responseType.GetProperty("IsSuccess")
            ?? responseType.GetProperty("Succeeded")
            ?? responseType.GetProperty("Success");
        if (isSuccessProperty != null && isSuccessProperty.PropertyType == typeof(bool))
        {
            var value = isSuccessProperty.GetValue(response);
            return value is bool isSuccess && !isSuccess;
        }

        return false;
    }
}
