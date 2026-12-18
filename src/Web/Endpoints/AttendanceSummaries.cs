using CleanArchitecture.Application.AttendanceSummaries;
using CleanArchitecture.Application.AttendanceSummaries.Commands.GenerateDailySummaries;
using CleanArchitecture.Application.AttendanceSummaries.Commands.RecalculateSummary;
using CleanArchitecture.Application.AttendanceSummaries.Queries;
using CleanArchitecture.Application.Attendances.Commands.ApproveOvertime;
using Microsoft.AspNetCore.Mvc;
using CleanArchitecture.Domain.Enums;

namespace CleanArchitecture.Web.Endpoints;

public class AttendanceSummaries : EndpointGroupBase
{
    public override void Map(WebApplication app)
    {
        var authGroup = app.MapGroup(this).RequireAuthorization();

        authGroup.MapGet(GetAttendanceSummaries, "");
        authGroup.MapPost(GenerateDailySummaries, "generate");
        authGroup.MapPost(RecalculateSummary, "{personaId:guid}/recalculate");

        // Las 3 rutas de aprobacion de horas extra van detras de su flag.
        // Se agrupan en un subgrupo porque los MapGet/MapPost custom del proyecto
        // devuelven IEndpointRouteBuilder y no permiten encadenar sobre una ruta sola.
        // Las URLs finales no cambian: el prefijo "overtime" se movio al grupo.
        var overtimeGroup = authGroup.MapGroup("overtime")
            .RequireFeature(TenantFeature.OvertimeApprovalWorkflow);

        overtimeGroup.MapGet(GetPendingOvertimeApprovals, "pending");
        overtimeGroup.MapPost(ApproveOvertime, "{summaryId:guid}/approve");
        overtimeGroup.MapPost(RejectOvertime, "{summaryId:guid}/reject");
    }

    public async Task<IResult> GetAttendanceSummaries(
        ISender sender,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 10,
        [FromQuery] Guid? groupId = null,
        [FromQuery] Guid? personId = null,
        [FromQuery] DateOnly? startDate = null,
        [FromQuery] DateOnly? endDate = null,
        [FromQuery] bool? wasLate = null,
        [FromQuery] bool? wasAbsent = null)
    {
        var query = new GetAttendanceSummariesQuery
        {
            PageNumber = pageNumber,
            PageSize = pageSize,
            GroupId = groupId,
            PersonaId = personId,
            StartDate = startDate,
            EndDate = endDate,
            WasLate = wasLate,
            WasAbsent = wasAbsent
        };

        var result = await sender.Send(query);
        return Results.Ok(result);
    }

    public async Task<IResult> GenerateDailySummaries(
        ISender sender,
        [FromQuery] Guid? tenantId = null,
        [FromQuery] DateOnly? date = null)
    {
        var command = new GenerateDailySummariesCommand
        {
            TenantId = tenantId,
            Date = date
        };

        var result = await sender.Send(command);

        if (!result.IsSuccess)
        {
            return Results.BadRequest(new
            {
                title = "Error generando resúmenes",
                detail = result.ErrorMessage,
                status = StatusCodes.Status400BadRequest
            });
        }

        return Results.Ok(new
        {
            success = true,
            message = $"Se generaron {result.Count} resúmenes de asistencia para {result.Date:yyyy-MM-dd}",
            count = result.Count,
            date = result.Date
        });
    }

    public async Task<IResult> RecalculateSummary(
        ISender sender,
        Guid personaId,
        [FromQuery] DateOnly? date = null)
    {
        var command = new RecalculateSummaryCommand
        {
            PersonaId = personaId,
            Date = date
        };

        var result = await sender.Send(command);

        if (!result.IsSuccess)
        {
            return Results.BadRequest(new
            {
                title = "Error recalculando resumen",
                detail = result.ErrorMessage,
                status = StatusCodes.Status400BadRequest
            });
        }

        return Results.Ok(new
        {
            success = true,
            message = "Resumen recalculado exitosamente",
            summary = result.Summary
        });
    }

    // ========== OVERTIME APPROVAL ENDPOINTS ==========

    public async Task<IResult> GetPendingOvertimeApprovals(
        ISender sender,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] Guid? groupId = null,
        [FromQuery] DateOnly? startDate = null,
        [FromQuery] DateOnly? endDate = null)
    {
        try
        {
            var query = new GetPendingOvertimeApprovalsQuery
            {
                PageNumber = pageNumber,
                PageSize = pageSize,
                GroupId = groupId,
                StartDate = startDate,
                EndDate = endDate
            };

            var result = await sender.Send(query);
            return Results.Ok(result);
        }
        catch (Exception ex)
        {
            return Results.BadRequest(new
            {
                title = "Error obteniendo overtime pendiente",
                detail = ex.Message,
                status = StatusCodes.Status400BadRequest
            });
        }
    }

    public async Task<IResult> ApproveOvertime(
        ISender sender,
        Guid summaryId,
        [FromBody] ApproveOvertimeRequest? request)
    {
        try
        {
            var command = new ApproveOvertimeCommand
            {
                SummaryId = summaryId,
                Notes = request?.Notes,
                ApprovedMinutes = request?.ApprovedMinutes
            };

            var result = await sender.Send(command);

            if (result.IsSuccess)
                return Results.Ok(result);

            return Results.BadRequest(new
            {
                title = "Error al aprobar overtime",
                detail = result.Message,
                status = StatusCodes.Status400BadRequest
            });
        }
        catch (Exception ex)
        {
            return Results.BadRequest(new
            {
                title = "Error al aprobar overtime",
                detail = ex.Message,
                status = StatusCodes.Status400BadRequest
            });
        }
    }

    public async Task<IResult> RejectOvertime(
        ISender sender,
        Guid summaryId,
        [FromBody] RejectOvertimeRequest? request)
    {
        try
        {
            var command = new RejectOvertimeCommand
            {
                SummaryId = summaryId,
                Reason = request?.Reason
            };

            var result = await sender.Send(command);

            if (result.IsSuccess)
                return Results.Ok(result);

            return Results.BadRequest(new
            {
                title = "Error al rechazar overtime",
                detail = result.Message,
                status = StatusCodes.Status400BadRequest
            });
        }
        catch (Exception ex)
        {
            return Results.BadRequest(new
            {
                title = "Error al rechazar overtime",
                detail = ex.Message,
                status = StatusCodes.Status400BadRequest
            });
        }
    }
}

// Request DTOs for overtime endpoints
public class ApproveOvertimeRequest
{
    public string? Notes { get; set; }
    public int? ApprovedMinutes { get; set; }
}

public class RejectOvertimeRequest
{
    public string? Reason { get; set; }
}
