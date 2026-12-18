using CleanArchitecture.Application.Features.Reports.Queries.GetPersonAttendanceDetail;
using CleanArchitecture.Application.Features.Reports.Queries.GetAttendanceConsolidated;
using CleanArchitecture.Application.Features.Reports.Queries.GetGroupDetail;
using Microsoft.AspNetCore.Mvc;
using CleanArchitecture.Application.Common.Exceptions;

namespace CleanArchitecture.Web.Endpoints;

public class Reports : EndpointGroupBase
{
    public override void Map(WebApplication app)
    {
        var authGroup = app.MapGroup(this).RequireAuthorization();

        // GET /api/reports/person/{personId}/attendance-detail
        authGroup.MapGet(GetPersonAttendanceDetail, "person/{personId:guid}/attendance-detail");

        // GET /api/reports/attendance-consolidated
        authGroup.MapGet(GetAttendanceConsolidated, "attendance-consolidated");

        // GET /api/reports/group/{groupId}/detail
        authGroup.MapGet(GetGroupDetail, "group/{groupId:guid}/detail");
    }

    /// <summary>
    /// Obtiene el historial completo de asistencias de una persona específica
    /// </summary>
    public async Task<IResult> GetPersonAttendanceDetail(
        ISender sender,
        Guid personId,
        [FromQuery] DateTime startDate,
        [FromQuery] DateTime endDate)
    {
        try
        {
            // Validación básica de fechas
            if (startDate > endDate)
            {
                return Results.BadRequest(new
                {
                    title = "Fechas inválidas",
                    detail = "La fecha de inicio no puede ser mayor a la fecha de fin",
                    status = StatusCodes.Status400BadRequest
                });
            }

            var query = new GetPersonAttendanceDetailQuery(
                personId,
                startDate,
                endDate
            );

            var result = await sender.Send(query);
            return Results.Ok(result);
        }
        catch (NotFoundException ex)
        {
            return Results.NotFound(new
            {
                title = "Persona no encontrada",
                detail = ex.Message,
                status = StatusCodes.Status404NotFound
            });
        }
        // El catch generico de abajo convertia esto en un 400. Una falla de AUTORIZACION no es
        // "pediste mal": con 400 el cliente cree que armo mal la request y nunca se entera de que
        // le falta el rol. Es el mismo patron que hacia que GET /tenants/{id} contestara 500.
        catch (ForbiddenAccessException)
        {
            return Results.Problem(
                statusCode: StatusCodes.Status403Forbidden,
                title: "Forbidden",
                detail: "No tenes permiso para ver esta informacion");
        }
        catch (Exception ex)
        {
            return Results.BadRequest(new
            {
                title = "Error obteniendo detalle de asistencias",
                detail = ex.Message,
                status = StatusCodes.Status400BadRequest
            });
        }
    }

    /// <summary>
    /// Obtiene reporte consolidado de asistencias por grupos
    /// </summary>
    public async Task<IResult> GetAttendanceConsolidated(
        ISender sender,
        [FromQuery] DateTime startDate,
        [FromQuery] DateTime endDate,
        [FromQuery] string? groupIds = null,
        [FromQuery] Guid? groupTypeId = null,
        [FromQuery] bool includeInactive = false)
    {
        try
        {
            // Validación básica de fechas
            if (startDate > endDate)
            {
                return Results.BadRequest(new
                {
                    title = "Fechas inválidas",
                    detail = "La fecha de inicio no puede ser mayor a la fecha de fin",
                    status = StatusCodes.Status400BadRequest
                });
            }

            // Parsear groupIds si viene como string separado por comas
            List<Guid>? parsedGroupIds = null;
            if (!string.IsNullOrWhiteSpace(groupIds))
            {
                var parts = groupIds.Split(',', StringSplitOptions.RemoveEmptyEntries);
                parsedGroupIds = new List<Guid>();
                foreach (var part in parts)
                {
                    if (Guid.TryParse(part.Trim(), out var groupId))
                    {
                        parsedGroupIds.Add(groupId);
                    }
                }
            }

            var query = new GetAttendanceConsolidatedQuery(
                startDate,
                endDate,
                parsedGroupIds,
                groupTypeId,
                includeInactive
            );

            var result = await sender.Send(query);
            return Results.Ok(result);
        }
        catch (NotFoundException ex)
        {
            return Results.NotFound(new
            {
                title = "Grupos no encontrados",
                detail = ex.Message,
                status = StatusCodes.Status404NotFound
            });
        }
        // El catch generico de abajo convertia esto en un 400. Una falla de AUTORIZACION no es
        // "pediste mal": con 400 el cliente cree que armo mal la request y nunca se entera de que
        // le falta el rol. Es el mismo patron que hacia que GET /tenants/{id} contestara 500.
        catch (ForbiddenAccessException)
        {
            return Results.Problem(
                statusCode: StatusCodes.Status403Forbidden,
                title: "Forbidden",
                detail: "No tenes permiso para ver esta informacion");
        }
        catch (Exception ex)
        {
            return Results.BadRequest(new
            {
                title = "Error obteniendo reporte consolidado",
                detail = ex.Message,
                status = StatusCodes.Status400BadRequest
            });
        }
    }

    /// <summary>
    /// Obtiene el reporte detallado de un grupo específico
    /// </summary>
    public async Task<IResult> GetGroupDetail(
        ISender sender,
        Guid groupId,
        [FromQuery] DateTime startDate,
        [FromQuery] DateTime endDate,
        [FromQuery] bool includeRawAttendances = false)
    {
        try
        {
            // Validación básica de fechas
            if (startDate > endDate)
            {
                return Results.BadRequest(new
                {
                    title = "Fechas inválidas",
                    detail = "La fecha de inicio no puede ser mayor a la fecha de fin",
                    status = StatusCodes.Status400BadRequest
                });
            }

            var query = new GetGroupDetailQuery(groupId, startDate, endDate, includeRawAttendances);
            var result = await sender.Send(query);
            return Results.Ok(result);
        }
        catch (ArgumentException ex)
        {
            return Results.BadRequest(new
            {
                title = "Rango de fechas inválido",
                detail = ex.Message,
                status = StatusCodes.Status400BadRequest
            });
        }
        catch (NotFoundException ex)
        {
            return Results.NotFound(new
            {
                title = "Grupo no encontrado",
                detail = ex.Message,
                status = StatusCodes.Status404NotFound
            });
        }
        // El catch generico de abajo convertia esto en un 400. Una falla de AUTORIZACION no es
        // "pediste mal": con 400 el cliente cree que armo mal la request y nunca se entera de que
        // le falta el rol. Es el mismo patron que hacia que GET /tenants/{id} contestara 500.
        catch (ForbiddenAccessException)
        {
            return Results.Problem(
                statusCode: StatusCodes.Status403Forbidden,
                title: "Forbidden",
                detail: "No tenes permiso para ver esta informacion");
        }
        catch (Exception ex)
        {
            return Results.BadRequest(new
            {
                title = "Error obteniendo detalle del grupo",
                detail = ex.Message,
                status = StatusCodes.Status400BadRequest
            });
        }
    }
}
