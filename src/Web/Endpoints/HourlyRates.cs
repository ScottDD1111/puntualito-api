using CleanArchitecture.Application.HourlyRates;
using CleanArchitecture.Application.HourlyRates.Commands.CreateHourlyRate;
using CleanArchitecture.Application.HourlyRates.Commands.UpdateHourlyRate;
using CleanArchitecture.Application.HourlyRates.Commands.DeleteHourlyRate;
using CleanArchitecture.Application.HourlyRates.Queries;
using CleanArchitecture.Domain.Enums;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using CleanArchitecture.Application.Common.Exceptions;

namespace CleanArchitecture.Web.Endpoints;

public class HourlyRates : EndpointGroupBase
{
    public override void Map(WebApplication app)
    {
        // Todo el grupo detras del flag de costos laborales.
        var authGroup = app.MapGroup(this)
            .RequireAuthorization()
            .RequireFeature(TenantFeature.LaborCosts);

        authGroup.MapGet(GetHourlyRates, "");
        authGroup.MapGet(GetHourlyRateById, "{id:guid}");
        authGroup.MapGet(ResolveRate, "resolve/{personaId:guid}");
        authGroup.MapGet(GetEarningsReport, "earnings-report");
        authGroup.MapPost(CreateHourlyRate, "");
        authGroup.MapPut(UpdateHourlyRate, "{id:guid}");
        authGroup.MapDelete(DeleteHourlyRate, "{id:guid}");
    }

    public async Task<IResult> GetHourlyRates(
        ISender sender,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 10,
        [FromQuery] Guid? groupId = null,
        [FromQuery] Guid? employeeCategoryId = null,
        [FromQuery] Guid? personaId = null,
        [FromQuery] RateType? rateType = null,
        [FromQuery] bool? isActive = null,
        [FromQuery] string? scopeLevel = null)
    {
        try
        {
            var query = new GetHourlyRatesQuery
            {
                PageNumber = pageNumber,
                PageSize = pageSize,
                GroupId = groupId,
                EmployeeCategoryId = employeeCategoryId,
                PersonaId = personaId,
                RateType = rateType,
                IsActive = isActive,
                ScopeLevel = scopeLevel
            };

            var result = await sender.Send(query);
            return Results.Ok(result);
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
                title = "Error obteniendo tarifas por hora",
                detail = ex.Message,
                status = StatusCodes.Status400BadRequest
            });
        }
    }

    public async Task<IResult> GetHourlyRateById(ISender sender, Guid id)
    {
        try
        {
            var query = new GetHourlyRateByIdQuery { HourlyRateId = id };
            var result = await sender.Send(query);

            if (result == null)
            {
                return Results.NotFound(new
                {
                    title = "Tarifa no encontrada",
                    detail = $"La tarifa con ID {id} no existe",
                    status = StatusCodes.Status404NotFound
                });
            }

            return Results.Ok(result);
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
                title = "Error obteniendo tarifa",
                detail = ex.Message,
                status = StatusCodes.Status400BadRequest
            });
        }
    }

    public async Task<IResult> ResolveRate(
        ISender sender,
        Guid personaId,
        [FromQuery] DateOnly? workDate = null,
        [FromQuery] RateType rateType = RateType.Regular)
    {
        try
        {
            var query = new ResolveRateQuery
            {
                PersonaId = personaId,
                WorkDate = workDate,
                RateType = rateType
            };

            var result = await sender.Send(query);

            if (result == null)
            {
                return Results.NotFound(new
                {
                    title = "Tarifa no configurada",
                    detail = $"No hay tarifa configurada para la persona {personaId}",
                    status = StatusCodes.Status404NotFound
                });
            }

            return Results.Ok(result);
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
                title = "Error resolviendo tarifa",
                detail = ex.Message,
                status = StatusCodes.Status400BadRequest
            });
        }
    }

    public async Task<IResult> GetEarningsReport(
        ISender sender,
        [FromQuery] Guid? personaId = null,
        [FromQuery] Guid? groupId = null,
        [FromQuery] DateOnly? startDate = null,
        [FromQuery] DateOnly? endDate = null)
    {
        try
        {
            var query = new GetEarningsReportQuery
            {
                PersonaId = personaId,
                GroupId = groupId,
                StartDate = startDate ?? DateOnly.FromDateTime(DateTime.Today.AddDays(-30)),
                EndDate = endDate ?? DateOnly.FromDateTime(DateTime.Today)
            };

            var result = await sender.Send(query);

            if (result == null)
            {
                return Results.BadRequest(new
                {
                    title = "Error en reporte de earnings",
                    detail = "El rango de fechas no puede exceder 3 meses",
                    status = StatusCodes.Status400BadRequest
                });
            }

            return Results.Ok(result);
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
                title = "Error obteniendo reporte de earnings",
                detail = ex.Message,
                status = StatusCodes.Status400BadRequest
            });
        }
    }



    public async Task<IResult> CreateHourlyRate(
        ISender sender,
        [FromBody] CreateHourlyRateCommand command)
    {
        var result = await sender.Send(command);

        if (result.IsSuccess)
        {
            return Results.Created($"/api/hourly-rates/{result.HourlyRateId}", result);
        }

        return Results.BadRequest(new
        {
            title = "Error al crear tarifa",
            detail = result.ErrorMessage,
            status = StatusCodes.Status400BadRequest
        });
    }

    public async Task<IResult> UpdateHourlyRate(
        ISender sender,
        Guid id,
        [FromBody] UpdateHourlyRateCommand command)
    {
        if (id != command.HourlyRateId)
        {
            return Results.BadRequest(new
            {
                title = "ID no coincide",
                detail = "El ID de la ruta no coincide con el ID del comando",
                status = StatusCodes.Status400BadRequest
            });
        }

        var result = await sender.Send(command);

        if (result.IsSuccess)
        {
            return Results.Ok(result);
        }

        return Results.BadRequest(new
        {
            title = "Error al actualizar tarifa",
            detail = result.ErrorMessage,
            status = StatusCodes.Status400BadRequest
        });
    }

    public async Task<IResult> DeleteHourlyRate(ISender sender, Guid id)
    {
        var command = new DeleteHourlyRateCommand { HourlyRateId = id };
        var result = await sender.Send(command);

        if (result.IsSuccess)
        {
            return Results.Ok(new
            {
                success = true,
                message = "Tarifa eliminada exitosamente"
            });
        }

        return Results.BadRequest(new
        {
            title = "Error al eliminar tarifa",
            detail = result.ErrorMessage,
            status = StatusCodes.Status400BadRequest
        });
    }
}
