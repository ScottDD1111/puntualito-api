using System.Security.Claims;
using CleanArchitecture.Application.Attendances.Commands.ApproveAttendance;
using CleanArchitecture.Application.Attendances.Commands.MarkAttendance;
using CleanArchitecture.Application.Attendances.Commands.MarkAttendanceSupervisor;
using CleanArchitecture.Application.Attendances.Commands.RejectAttendance;
using CleanArchitecture.Application.Attendances.Queries.GetPendingApprovals;
using CleanArchitecture.Application.Common.Exceptions;
using CleanArchitecture.Application.Features.Attendances.Queries.GetAttendanceHistory;
using CleanArchitecture.Application.Features.Attendances.Queries.GetAttendanceHistoryByPersonId;
using CleanArchitecture.Application.Features.Attendances.Queries.GetAttendancesByGroup;
using CleanArchitecture.Application.Features.Attendances.Queries.GetAttendancesByTenantOrPerson;
using CleanArchitecture.Application.Features.Attendances.Queries.GetAttendanceStats;
using CleanArchitecture.Domain.Enums;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using ValidationException = System.ComponentModel.DataAnnotations.ValidationException;

namespace CleanArchitecture.Web.Endpoints;

public class Attendances : EndpointGroupBase
{
    public override void Map(WebApplication app)
    {
        // Anonymous endpoints
        app.MapGroup(this)
            .AllowAnonymous()
            .MapPost(MarkAttendance, "mark")
            .MapPost(MarkAttendanceSupervisor, "mark/supervisor");

        // Protected endpoints
        app.MapGroup(this)
            .RequireAuthorization()
            .MapGet(GetAttendanceHistory, "history")
            .MapGet(GetAttendanceHistoryByPersonId, "history/person/{personId}")
            .MapGet(GetAttendancesByGroup, "group/{groupId}")
            .MapGet(GetRealTimeStates, "states")
            .MapGet(GetAttendancesByTenantOrPerson, "history/filter")
            .MapGet(GetAttendanceStats, "stats")
            .MapPost(SyncAttendances, "sync")
            // Approval endpoints
            .MapGet(GetPendingApprovals, "pending-approvals")
            .MapPost(ApproveAttendance, "{attendanceId}/approve")
            .MapPost(RejectAttendance, "{attendanceId}/reject")
            .MapPost(BulkApproveAttendances, "bulk-approve");
    }

    public async Task<IResult> MarkAttendance(ISender sender, [FromBody] MarkAttendanceCommand command)
    {
        try
        {
            var result = await sender.Send(command);
            return Results.Ok(result);
        }
        catch (Exception ex)
        {
            return Results.BadRequest(new
            {
                title = "Error al marcar asistencia",
                detail = ex.Message,
                status = StatusCodes.Status400BadRequest
            });
        }
    }

    // 🆕 NUEVO ENDPOINT: SUPERVISOR_ASSISTED
    public async Task<IResult> MarkAttendanceSupervisor(ISender sender, [FromBody] MarkAttendanceSupervisorCommand command)
    {
        try
        {
            var result = await sender.Send(command);
            
            if (result.Succeeded)
            {
                return Results.Ok(result);
            }
            
            return Results.BadRequest(new
            {
                title = "Error al marcar asistencia supervisada",
                detail = result.ErrorMessage,
                status = StatusCodes.Status400BadRequest
            });
        }
        catch (Exception ex)
        {
            return Results.BadRequest(new
            {
                title = "Error al marcar asistencia supervisada",
                detail = ex.Message,
                status = StatusCodes.Status400BadRequest
            });
        }
    }

    public async Task<IResult> GetAttendanceHistory(
    ISender sender,
    [FromQuery] int pageNumber = 1,
    [FromQuery] int pageSize = 10,
    [FromQuery] Guid? personId = null,
    [FromQuery] Guid? groupId = null,
    [FromQuery] DateTime? fromDate = null,
    [FromQuery] DateTime? toDate = null,
    [FromQuery] AttendanceType? attendanceType = null,
    [FromQuery] AttendanceStatus? status = null,
    [FromQuery] string? searchTerm = null,
    [FromQuery] string? sortBy = "Timestamp",
    [FromQuery] string? sortDirection = "DESC")
{
    try
    {
        var query = new GetAttendanceHistoryQuery
        {
            PageNumber = pageNumber,
            PageSize = pageSize,
            PersonId = personId,
            GroupId = groupId,
            FromDate = fromDate,
            ToDate = toDate,
            AttendanceType = attendanceType,
            Status = status,
            SearchTerm = searchTerm,
            SortBy = sortBy,
            SortDirection = sortDirection
        };

        var result = await sender.Send(query);
        return Results.Ok(result);
    }
    catch (ValidationException ex)
    {
        // Error específico de validación de rango de fechas
        return Results.BadRequest(new
        {
            title = "Rango de fechas inválido",
            detail = ex.Message,
            status = StatusCodes.Status400BadRequest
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
            title = "Error obteniendo historial de asistencias",
            detail = ex.Message,
            status = StatusCodes.Status400BadRequest
        });
    }
}
    
    
    
    public async Task<IResult> GetAttendanceHistoryByPersonId(
        ISender sender,
        Guid personId,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] DateTime? fromDate = null,
        [FromQuery] DateTime? toDate = null,
        [FromQuery] string? attendanceType = null,
        [FromQuery] string? sortBy = "Timestamp",
        [FromQuery] string? sortDirection = "DESC")
    {
        try
        {
            // Validaciones
            if (personId == Guid.Empty)
            {
                return Results.BadRequest(new
                {
                    title = "ID de persona inválido",
                    detail = "El ID de la persona no puede estar vacío",
                    status = StatusCodes.Status400BadRequest
                });
            }

            if (pageNumber < 1) pageNumber = 1;
            if (pageSize < 1) pageSize = 20;
            if (pageSize > 100) pageSize = 100;

            var query = new GetAttendanceHistoryByPersonIdQuery
            {
                PersonId = personId,
                PageNumber = pageNumber,
                PageSize = pageSize,
                FromDate = fromDate,
                ToDate = toDate,
                AttendanceType = !string.IsNullOrEmpty(attendanceType) && Enum.TryParse<AttendanceType>(attendanceType, true, out var type) ? type : null,
                SortBy = sortBy ?? "Timestamp",
                SortDirection = sortDirection ?? "DESC"
            };

            var result = await sender.Send(query);
            return Results.Ok(result);
        }
        catch (Exception ex)
        {
            return Results.BadRequest(new
            {
                title = "Error obteniendo historial de persona",
                detail = ex.Message,
                status = StatusCodes.Status400BadRequest
            });
        }
    }
    
    

    public async Task<IResult> GetAttendancesByGroup(
        ISender sender,
        Guid groupId,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 50,
        [FromQuery] Guid? personId = null,
        [FromQuery] DateTime? fromDate = null,
        [FromQuery] DateTime? toDate = null,
        [FromQuery] AttendanceType? attendanceType = null,
        [FromQuery] AttendanceStatus? status = null,
        [FromQuery] string? searchTerm = null,
        [FromQuery] string? sortBy = "Timestamp",
        [FromQuery] string? sortDirection = "DESC")
    {
        try
        {
            if (groupId == Guid.Empty)
            {
                return Results.BadRequest(new
                {
                    title = "ID de grupo inválido",
                    detail = "El ID del grupo no puede estar vacío",
                    status = StatusCodes.Status400BadRequest
                });
            }

            var query = new GetAttendancesByGroupQuery
            {
                GroupId = groupId,
                PersonId = personId,
                PageNumber = pageNumber,
                PageSize = pageSize,
                FromDate = fromDate,
                ToDate = toDate,
                AttendanceType = attendanceType,
                Status = status,
                SearchTerm = searchTerm,
                SortBy = sortBy,
                SortDirection = sortDirection
            };

            var result = await sender.Send(query);
            return Results.Ok(result);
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
        catch (Application.Common.Exceptions.ValidationException ex)
        {
            return Results.BadRequest(new
            {
                title = "Rango de fechas inválido",
                detail = ex.Message,
                status = StatusCodes.Status400BadRequest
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
                title = "Error obteniendo asistencias del grupo",
                detail = ex.Message,
                status = StatusCodes.Status400BadRequest
            });
        }
    }
    
    
    public async Task<IResult> GetRealTimeStates(
        ISender sender,
        [FromQuery] Guid? groupId = null,
        [FromQuery] DateTime? workDate = null,
        [FromQuery] string? filterByState = null,
        [FromQuery] bool onlyActivePersons = true)
    {
        try
        {
            var query = new GetRealTimeStatesQuery
            {
                GroupId = groupId,
                WorkDate = workDate,
                FilterByState = !string.IsNullOrEmpty(filterByState) && Enum.TryParse<AttendanceCurrentState>(filterByState, true, out var state) ? state : null,
                OnlyActivePersons = onlyActivePersons
            };

            var result = await sender.Send(query);
            return Results.Ok(result);
        }
        catch (Exception ex)
        {
            return Results.BadRequest(new
            {
                title = "Error obteniendo estados en tiempo real",
                detail = ex.Message,
                status = StatusCodes.Status400BadRequest
            });
        }
    }

public async Task<IResult> GetAttendancesByTenantOrPerson(
    ISender sender,
    [FromQuery] Guid? tenantId = null,
    [FromQuery] Guid? personId = null,
    [FromQuery] int pageNumber = 1,
    [FromQuery] int pageSize = 50,
    [FromQuery] DateTime? fromDate = null,
    [FromQuery] DateTime? toDate = null,
    [FromQuery] AttendanceType? attendanceType = null,
    [FromQuery] AttendanceStatus? status = null,
    [FromQuery] string? searchTerm = null,
    [FromQuery] string? sortBy = "Timestamp",
    [FromQuery] string? sortDirection = "DESC")
{
    try
    {
        if (tenantId == null && personId == null)
        {
            return Results.BadRequest(new
            {
                title = "Falta filtro",
                detail = "Debe especificar al menos tenantId o personId",
                status = StatusCodes.Status400BadRequest
            });
        }

        var query = new GetAttendancesByTenantOrPersonQuery
        {
            TenantId = tenantId,
            PersonId = personId,
            PageNumber = pageNumber,
            PageSize = pageSize,
            FromDate = fromDate,
            ToDate = toDate,
            AttendanceType = attendanceType,
            Status = status,
            SearchTerm = searchTerm,
            SortBy = sortBy,
            SortDirection = sortDirection
        };

        var result = await sender.Send(query);
        return Results.Ok(result);
    }
    catch (NotFoundException ex)
    {
        return Results.NotFound(new
        {
            title = "Recurso no encontrado",
            detail = ex.Message,
            status = StatusCodes.Status404NotFound
        });
    }
    catch (Application.Common.Exceptions.ValidationException ex)
    {
        return Results.BadRequest(new
        {
            title = "Acceso denegado",
            detail = ex.Message,
            status = StatusCodes.Status400BadRequest
        });
    }
    catch (ValidationException ex)
    {
        return Results.BadRequest(new
        {
            title = "Rango de fechas inválido",
            detail = ex.Message,
            status = StatusCodes.Status400BadRequest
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
            title = "Error obteniendo asistencias",
            detail = ex.Message,
            status = StatusCodes.Status400BadRequest
        });
    }
}

    public async Task<Results<Ok<AttendanceSyncResponse>, BadRequest<string>, NotFound>> SyncAttendances(
     ISender sender,
     AttendanceSyncRequest request)
    {
        try
        {
            var command = new SyncAttendancesCommand
            {
                Request = request
            };

            var result = await sender.Send(command);
            return TypedResults.Ok(result);
        }
        catch (ForbiddenAccessException ex)
        {
            return TypedResults.BadRequest(ex.Message);
        }
        catch (Exception ex)
        {
            return TypedResults.BadRequest($"Sync failed: {ex.Message}");
        }
    }
    
    public async Task<IResult> GetAttendanceStats(
        ISender sender,
        [FromQuery] DateTime? date = null,
        [FromQuery] Guid? groupId = null)
    {
        try
        {
            var query = new GetAttendanceStatsQuery
            {
                Date = date,
                GroupId = groupId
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
                title = "Error obteniendo estadísticas",
                detail = ex.Message,
                status = StatusCodes.Status400BadRequest
            });
        }
    }

    // ========== APPROVAL ENDPOINTS ==========

    public async Task<IResult> GetPendingApprovals(
        ISender sender,
        [FromQuery] Guid? groupId = null,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] DateTime? fromDate = null,
        [FromQuery] DateTime? toDate = null)
    {
        try
        {
            var query = new GetPendingApprovalsQuery
            {
                GroupId = groupId,
                PageNumber = pageNumber,
                PageSize = pageSize,
                FromDate = fromDate,
                ToDate = toDate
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
                title = "Error obteniendo aprobaciones pendientes",
                detail = ex.Message,
                status = StatusCodes.Status400BadRequest
            });
        }
    }

    public async Task<IResult> ApproveAttendance(
        ISender sender,
        Guid attendanceId,
        [FromBody] ApproveAttendanceRequest? request)
    {
        try
        {
            var command = new ApproveAttendanceCommand
            {
                AttendanceId = attendanceId,
                Notes = request?.Notes
            };

            var result = await sender.Send(command);

            if (result.IsSuccess)
            {
                return Results.Ok(result);
            }

            return Results.BadRequest(new
            {
                title = "Error al aprobar asistencia",
                detail = result.Message,
                status = StatusCodes.Status400BadRequest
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
                title = "Error al aprobar asistencia",
                detail = ex.Message,
                status = StatusCodes.Status400BadRequest
            });
        }
    }

    public async Task<IResult> RejectAttendance(
        ISender sender,
        Guid attendanceId,
        [FromBody] RejectAttendanceRequest? request)
    {
        try
        {
            var command = new RejectAttendanceCommand
            {
                AttendanceId = attendanceId,
                Reason = request?.Reason
            };

            var result = await sender.Send(command);

            if (result.IsSuccess)
            {
                return Results.Ok(result);
            }

            return Results.BadRequest(new
            {
                title = "Error al rechazar asistencia",
                detail = result.Message,
                status = StatusCodes.Status400BadRequest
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
                title = "Error al rechazar asistencia",
                detail = ex.Message,
                status = StatusCodes.Status400BadRequest
            });
        }
    }

    public async Task<IResult> BulkApproveAttendances(
        ISender sender,
        [FromBody] BulkApproveAttendancesRequest request)
    {
        try
        {
            if (request.AttendanceIds == null || request.AttendanceIds.Count == 0)
            {
                return Results.BadRequest(new
                {
                    title = "IDs requeridos",
                    detail = "Debe proporcionar al menos un ID de asistencia",
                    status = StatusCodes.Status400BadRequest
                });
            }

            var command = new BulkApproveAttendanceCommand
            {
                AttendanceIds = request.AttendanceIds,
                Notes = request.Notes
            };

            var result = await sender.Send(command);

            if (result.IsSuccess)
            {
                return Results.Ok(result);
            }

            return Results.BadRequest(new
            {
                title = "Error en aprobación masiva",
                detail = result.Message,
                status = StatusCodes.Status400BadRequest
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
                title = "Error en aprobación masiva",
                detail = ex.Message,
                status = StatusCodes.Status400BadRequest
            });
        }
    }
}

// Request DTOs for approval endpoints
public class ApproveAttendanceRequest
{
    public string? Notes { get; set; }
}

public class RejectAttendanceRequest
{
    public string? Reason { get; set; }
}

public class BulkApproveAttendancesRequest
{
    public List<Guid> AttendanceIds { get; set; } = new();
    public string? Notes { get; set; }
}
