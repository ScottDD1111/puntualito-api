using CleanArchitecture.Application.ShiftTemplates;
using CleanArchitecture.Application.ShiftTemplates.Commands.CreateShiftTemplate;
using CleanArchitecture.Application.ShiftTemplates.Commands.UpdateShiftTemplate;
using CleanArchitecture.Application.ShiftTemplates.Commands.DeleteShiftTemplate;
using CleanArchitecture.Application.ShiftTemplates.Queries;
using Microsoft.AspNetCore.Mvc;

namespace CleanArchitecture.Web.Endpoints;

public class ShiftTemplates : EndpointGroupBase
{
    public override void Map(WebApplication app)
    {
        var authGroup = app.MapGroup(this).RequireAuthorization();

        authGroup.MapGet(GetShiftTemplates, "");
        authGroup.MapGet(GetShiftTemplateById, "{id:guid}");
        authGroup.MapPost(CreateShiftTemplate, "");
        authGroup.MapPut(UpdateShiftTemplate, "{id:guid}");
        authGroup.MapDelete(DeleteShiftTemplate, "{id:guid}");
    }

    public async Task<IResult> GetShiftTemplates(
        ISender sender,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 10,
        [FromQuery] bool? isActive = null,
        [FromQuery] string? search = null)
    {
        try
        {
            var query = new GetShiftTemplatesQuery
            {
                PageNumber = pageNumber,
                PageSize = pageSize,
                IsActive = isActive,
                Search = search
            };

            var result = await sender.Send(query);
            return Results.Ok(result);
        }
        catch (Exception ex)
        {
            return Results.BadRequest(new
            {
                title = "Error obteniendo plantillas de turno",
                detail = ex.Message,
                status = StatusCodes.Status400BadRequest
            });
        }
    }

    public async Task<IResult> GetShiftTemplateById(ISender sender, Guid id)
    {
        try
        {
            var query = new GetShiftTemplateByIdQuery { ShiftTemplateId = id };
            var result = await sender.Send(query);

            if (result == null)
            {
                return Results.NotFound(new
                {
                    title = "Plantilla de turno no encontrada",
                    detail = $"La plantilla de turno con ID {id} no existe",
                    status = StatusCodes.Status404NotFound
                });
            }

            return Results.Ok(result);
        }
        catch (Exception ex)
        {
            return Results.BadRequest(new
            {
                title = "Error obteniendo plantilla de turno",
                detail = ex.Message,
                status = StatusCodes.Status400BadRequest
            });
        }
    }

    public async Task<IResult> CreateShiftTemplate(
        ISender sender,
        [FromBody] CreateShiftTemplateCommand command)
    {
        var result = await sender.Send(command);

        if (result.IsSuccess)
        {
            return Results.Created($"/api/shift-templates/{result.ShiftTemplateId}", result);
        }

        return Results.BadRequest(new
        {
            title = "Error al crear plantilla de turno",
            detail = result.ErrorMessage,
            status = StatusCodes.Status400BadRequest
        });
    }

    public async Task<IResult> UpdateShiftTemplate(
        ISender sender,
        Guid id,
        [FromBody] UpdateShiftTemplateCommand command)
    {
        if (id != command.ShiftTemplateId)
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
            title = "Error al actualizar plantilla de turno",
            detail = result.ErrorMessage,
            status = StatusCodes.Status400BadRequest
        });
    }

    public async Task<IResult> DeleteShiftTemplate(ISender sender, Guid id)
    {
        var command = new DeleteShiftTemplateCommand { ShiftTemplateId = id };
        var result = await sender.Send(command);

        if (result.IsSuccess)
        {
            return Results.Ok(new
            {
                success = true,
                message = "Plantilla de turno eliminada exitosamente"
            });
        }

        return Results.BadRequest(new
        {
            title = "Error al eliminar plantilla de turno",
            detail = result.ErrorMessage,
            status = StatusCodes.Status400BadRequest
        });
    }
}
