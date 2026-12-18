using CleanArchitecture.Application.ScheduleAssignments;
using CleanArchitecture.Application.ScheduleAssignments.Commands.CreateScheduleAssignment;
using CleanArchitecture.Application.ScheduleAssignments.Commands.DeleteScheduleAssignment;
using CleanArchitecture.Application.ScheduleAssignments.Commands.UpdateScheduleAssignment;
using CleanArchitecture.Application.ScheduleAssignments.Queries;
using CleanArchitecture.Domain.Enums;
using Microsoft.AspNetCore.Mvc;

namespace CleanArchitecture.Web.Endpoints;

public class ScheduleAssignments : EndpointGroupBase
{
    public override void Map(WebApplication app)
    {
        var authGroup = app.MapGroup(this).RequireAuthorization();

        authGroup.MapGet(GetScheduleAssignments, "");
        authGroup.MapGet(GetMyWeeklySchedule, "my-weekly");
        authGroup.MapGet(GetPersonWeeklySchedule, "person/{personId:guid}/weekly");
        authGroup.MapPost(CreateScheduleAssignment, "");
        authGroup.MapPut(UpdateScheduleAssignment, "{id:guid}");
        authGroup.MapDelete(DeleteScheduleAssignment, "{id:guid}");
    }

    public async Task<IResult> GetScheduleAssignments(
        ISender sender,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 10,
        [FromQuery] Guid? groupId = null,
        [FromQuery] Guid? personId = null,
        [FromQuery] Guid? shiftTemplateId = null,
        [FromQuery] WorkDayOfWeek? dayOfWeek = null,
        [FromQuery] bool? isActive = null,
        [FromQuery] DateOnly? effectiveDate = null)
    {
        try
        {
            var query = new GetScheduleAssignmentsQuery
            {
                PageNumber = pageNumber,
                PageSize = pageSize,
                GroupId = groupId,
                PersonaId = personId,
                ShiftTemplateId = shiftTemplateId,
                DayOfWeek = dayOfWeek,
                IsActive = isActive,
                EffectiveDate = effectiveDate
            };

            var result = await sender.Send(query);
            return Results.Ok(result);
        }
        catch (Exception ex)
        {
            return Results.BadRequest(new
            {
                title = "Error obteniendo asignaciones de horario",
                detail = ex.Message,
                status = StatusCodes.Status400BadRequest
            });
        }
    }

    public async Task<IResult> GetMyWeeklySchedule(
        ISender sender,
        [FromQuery] DateOnly? weekStartDate = null)
    {
        try
        {
            var query = new GetMyWeeklyScheduleQuery
            {
                WeekStartDate = weekStartDate
            };

            var result = await sender.Send(query);

            if (!result.IsSuccess)
            {
                return Results.BadRequest(new
                {
                    title = "Error obteniendo tu horario",
                    detail = result.ErrorMessage,
                    status = StatusCodes.Status400BadRequest
                });
            }

            return Results.Ok(result);
        }
        catch (Exception ex)
        {
            return Results.BadRequest(new
            {
                title = "Error obteniendo tu horario",
                detail = ex.Message,
                status = StatusCodes.Status400BadRequest
            });
        }
    }

    public async Task<IResult> GetPersonWeeklySchedule(
        ISender sender,
        Guid personId,
        [FromQuery] DateOnly? weekStartDate = null)
    {
        try
        {
            var query = new GetPersonWeeklyScheduleQuery
            {
                PersonaId = personId,
                WeekStartDate = weekStartDate
            };

            var result = await sender.Send(query);

            if (!result.IsSuccess)
            {
                return Results.BadRequest(new
                {
                    title = "Error obteniendo horario semanal",
                    detail = result.ErrorMessage,
                    status = StatusCodes.Status400BadRequest
                });
            }

            return Results.Ok(result);
        }
        catch (Exception ex)
        {
            return Results.BadRequest(new
            {
                title = "Error obteniendo horario semanal",
                detail = ex.Message,
                status = StatusCodes.Status400BadRequest
            });
        }
    }

    public async Task<IResult> CreateScheduleAssignment(
        ISender sender,
        [FromBody] CreateScheduleAssignmentCommand command)
    {
        var result = await sender.Send(command);

        if (result.IsSuccess)
        {
            return Results.Created($"/api/schedule-assignments/{result.ScheduleAssignmentId}", result);
        }

        return Results.BadRequest(new
        {
            title = "Error al crear asignación de horario",
            detail = result.ErrorMessage,
            status = StatusCodes.Status400BadRequest
        });
    }

    public async Task<IResult> UpdateScheduleAssignment(
        ISender sender,
        Guid id,
        [FromBody] UpdateScheduleAssignmentCommand command)
    {
        command.ScheduleAssignmentId = id;
        var result = await sender.Send(command);

        if (result.IsSuccess)
        {
            return Results.Ok(result);
        }

        return Results.BadRequest(new
        {
            title = "Error al actualizar asignación de horario",
            detail = result.ErrorMessage,
            status = StatusCodes.Status400BadRequest
        });
    }

    public async Task<IResult> DeleteScheduleAssignment(ISender sender, Guid id)
    {
        var command = new DeleteScheduleAssignmentCommand { ScheduleAssignmentId = id };
        var result = await sender.Send(command);

        if (result.IsSuccess)
        {
            return Results.Ok(new
            {
                success = true,
                message = "Asignación de horario eliminada exitosamente"
            });
        }

        return Results.BadRequest(new
        {
            title = "Error al eliminar asignación de horario",
            detail = result.ErrorMessage,
            status = StatusCodes.Status400BadRequest
        });
    }
}
