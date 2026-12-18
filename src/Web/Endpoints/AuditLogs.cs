using CleanArchitecture.Application.AuditLogs.Queries.GetAuditLogs;
using CleanArchitecture.Domain.Enums;
using Microsoft.AspNetCore.Mvc;
using LogLevel = CleanArchitecture.Domain.Enums.LogLevel;

namespace CleanArchitecture.Web.Endpoints;

public class AuditLogs : EndpointGroupBase
{
    public override void Map(WebApplication app)
    {
        app.MapGroup(this)
            .RequireAuthorization(policy => policy.RequireRole("SUPER_ADMIN"))
            .MapGet(GetAuditLogs, string.Empty)
            .MapGet(GetAuditLogDetails, "{logId:guid}");
    }

    /// <summary>
    /// Obtiene logs de auditoría con filtros y paginación
    /// </summary>
    public async Task<IResult> GetAuditLogs(
        ISender sender,
        [FromQuery] Guid? tenantId = null,
        [FromQuery] string? action = null,
        [FromQuery] LogLevel? logLevel = null,
        [FromQuery] EventType? eventType = null,
        [FromQuery] DateTime? fromDate = null,
        [FromQuery] DateTime? toDate = null,
        [FromQuery] bool? success = null,
        [FromQuery] Guid? userId = null,
        [FromQuery] Guid? personId = null,
        [FromQuery] string? searchTerm = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        [FromQuery] string? sortBy = "Timestamp",
        [FromQuery] string? sortDirection = "DESC")
    {
        try
        {
            // Validaciones básicas
            if (page < 1) page = 1;
            if (pageSize < 1) pageSize = 50;
            if (pageSize > 200) pageSize = 200; // Límite máximo

            if (fromDate.HasValue && toDate.HasValue && fromDate.Value > toDate.Value)
            {
                return Results.BadRequest(new
                {
                    title = "Rango de fechas inválido",
                    detail = "La fecha inicial no puede ser mayor que la fecha final",
                    status = StatusCodes.Status400BadRequest
                });
            }

            var query = new GetAuditLogsQuery
            {
                TenantId = tenantId,
                Action = action,
                LogLevel = logLevel,
                EventType = eventType,
                FromDate = fromDate,
                ToDate = toDate,
                Success = success,
                UserId = userId,
                PersonId = personId,
                SearchTerm = searchTerm,
                Page = page,
                PageSize = pageSize,
                SortBy = sortBy ?? "Timestamp",
                SortDirection = sortDirection ?? "DESC"
            };

            var result = await sender.Send(query);
            return Results.Ok(result);
        }
        catch (UnauthorizedAccessException)
        {
            return Results.Unauthorized();
        }
        catch (Exception ex)
        {
            return Results.BadRequest(new
            {
                title = "Error obteniendo logs de auditoría",
                detail = ex.Message,
                status = StatusCodes.Status400BadRequest
            });
        }
    }

    /// <summary>
    /// Obtiene el detalle completo de un log específico
    /// </summary>
    public async Task<IResult> GetAuditLogDetails(
        ISender sender,
        Guid logId)
    {
        try
        {
            if (logId == Guid.Empty)
            {
                return Results.BadRequest(new
                {
                    title = "ID de log inválido",
                    detail = "El ID del log no puede estar vacío",
                    status = StatusCodes.Status400BadRequest
                });
            }

            var query = new GetAuditLogDetailsQuery { LogId = logId };
            var result = await sender.Send(query);
            return Results.Ok(result);
        }
        catch (NotFoundException)
        {
            return Results.NotFound(new
            {
                title = "Log no encontrado",
                detail = $"El log con ID {logId} no existe",
                status = StatusCodes.Status404NotFound
            });
        }
        catch (UnauthorizedAccessException)
        {
            return Results.Unauthorized();
        }
        catch (Exception ex)
        {
            return Results.BadRequest(new
            {
                title = "Error obteniendo detalle del log",
                detail = ex.Message,
                status = StatusCodes.Status400BadRequest
            });
        }
    }
}
