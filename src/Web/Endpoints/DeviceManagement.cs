using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Devices;
using CleanArchitecture.Application.Devices.Commands;
using CleanArchitecture.Application.Devices.Queries;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using CleanArchitecture.Domain.Enums;

namespace CleanArchitecture.Web.Endpoints;

public class DeviceManagement : EndpointGroupBase
{
    public override void Map(WebApplication app)
    {
        var authGroup = app.MapGroup(this)
            .RequireAuthorization()
            .RequireFeature(TenantFeature.BiometricDevices);

        authGroup.MapGet(GetDevices, "");
        authGroup.MapGet(GetDeviceById, "{id:guid}");
        authGroup.MapPost(CreateDevice, "");
        authGroup.MapPut(UpdateDevice, "{id:guid}");
        authGroup.MapDelete(DeleteDevice, "{id:guid}");
        authGroup.MapGet(GetDeviceLogs, "{id:guid}/logs");
        authGroup.MapGet(GetUnmatchedLogs, "unmatched-logs");
    }

    public async Task<IResult> GetDevices(
        ISender sender,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 10,
        [FromQuery] string? deviceType = null,
        [FromQuery] bool? isActive = null,
        [FromQuery] Guid? groupId = null,
        [FromQuery] string? searchTerm = null)
    {
        try
        {
            var query = new GetDevicesQuery
            {
                PageNumber = pageNumber,
                PageSize = pageSize,
                DeviceType = deviceType,
                IsActive = isActive,
                GroupId = groupId,
                SearchTerm = searchTerm
            };

            var result = await sender.Send(query);
            return Results.Ok(result);
        }
        catch (Exception ex)
        {
            return Results.BadRequest(new
            {
                title = "Error obteniendo dispositivos",
                detail = ex.Message,
                status = StatusCodes.Status400BadRequest
            });
        }
    }

    public async Task<IResult> GetDeviceById(ISender sender, Guid id)
    {
        try
        {
            var query = new GetDeviceByIdQuery { DeviceId = id };
            var result = await sender.Send(query);

            if (result == null)
            {
                return Results.NotFound(new
                {
                    title = "Dispositivo no encontrado",
                    detail = $"El dispositivo con ID {id} no existe",
                    status = StatusCodes.Status404NotFound
                });
            }

            return Results.Ok(result);
        }
        catch (Exception ex)
        {
            return Results.BadRequest(new
            {
                title = "Error obteniendo dispositivo",
                detail = ex.Message,
                status = StatusCodes.Status400BadRequest
            });
        }
    }

    public async Task<IResult> CreateDevice(
        ISender sender,
        [FromBody] CreateDeviceCommand command)
    {
        var result = await sender.Send(command);

        if (result.IsSuccess)
        {
            return Results.Created($"/api/device-management/{result.DeviceId}", result);
        }

        return Results.BadRequest(new
        {
            title = "Error al registrar dispositivo",
            detail = result.ErrorMessage,
            status = StatusCodes.Status400BadRequest
        });
    }

    public async Task<IResult> UpdateDevice(
        ISender sender,
        Guid id,
        [FromBody] UpdateDeviceCommand command)
    {
        if (id != command.DeviceId)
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
            title = "Error al actualizar dispositivo",
            detail = result.ErrorMessage,
            status = StatusCodes.Status400BadRequest
        });
    }

    public async Task<IResult> DeleteDevice(ISender sender, Guid id)
    {
        var command = new DeleteDeviceCommand { DeviceId = id };
        var result = await sender.Send(command);

        if (result.IsSuccess)
        {
            return Results.Ok(new
            {
                success = true,
                message = "Dispositivo eliminado exitosamente"
            });
        }

        return Results.BadRequest(new
        {
            title = "Error al eliminar dispositivo",
            detail = result.ErrorMessage,
            status = StatusCodes.Status400BadRequest
        });
    }

    public async Task<IResult> GetDeviceLogs(
        IApplicationDbContext context,
        IUser currentUserService,
        IRolePermissionService roles,
        IAppLogger logger,
        Guid id,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? tableType = null,
        [FromQuery] bool? processed = null)
    {
        try
        {
            logger.LogInformation("Getting device logs for {DeviceId}", typeof(DeviceManagement), id);

            // Validate authentication
            var currentUserId = currentUserService.PersonaId;
            if (string.IsNullOrEmpty(currentUserId) || !Guid.TryParse(currentUserId, out var currentUserGuid))
            {
                return Results.Unauthorized();
            }

            var currentPersona = await context.Personas
                .FirstOrDefaultAsync(p => p.PersonaId == currentUserGuid);

            if (currentPersona == null)
            {
                return Results.Unauthorized();
            }

            // Mismo criterio que el resto del grupo: los logs del reloj son las marcas crudas de
            // TODA la nomina. Va a mano y no con [Authorize] porque este endpoint no pasa por
            // MediatR: se resuelve inline, asi que no hay Query sobre la cual poner el atributo.
            if (!await roles.HasAnyRoleAsync(currentUserGuid, "ADMIN", "SUPER_ADMIN"))
            {
                return Results.Problem(
                    statusCode: StatusCodes.Status403Forbidden,
                    title: "Forbidden",
                    detail: "Solo administradores pueden ver los logs de dispositivos");
            }

            // Verify device belongs to tenant
            var device = await context.Devices
                .FirstOrDefaultAsync(d => d.DeviceId == id);

            if (device == null)
            {
                return Results.NotFound(new
                {
                    title = "Dispositivo no encontrado",
                    detail = $"El dispositivo con ID {id} no existe",
                    status = StatusCodes.Status404NotFound
                });
            }

            if (currentPersona.TenantId != null && currentPersona.TenantId != device.TenantId)
            {
                return Results.Unauthorized();
            }

            // Query logs
            var query = context.DeviceRawLogs
                .Where(l => l.DeviceId == id)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(tableType))
            {
                query = query.Where(l => l.TableType == tableType);
            }

            if (processed.HasValue)
            {
                query = query.Where(l => l.Processed == processed.Value);
            }

            var totalCount = await query.CountAsync();

            var items = await query
                .OrderByDescending(l => l.ReceivedAt)
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .Select(l => new DeviceRawLogDto
                {
                    DeviceRawLogId = l.DeviceRawLogId,
                    DeviceSerialNumber = l.DeviceSerialNumber,
                    TableType = l.TableType,
                    RecordCount = l.RecordCount,
                    ReceivedAt = l.ReceivedAt,
                    ClockSkewSeconds = l.ClockSkewSeconds,
                    Processed = l.Processed,
                    ProcessedAt = l.ProcessedAt,
                    ProcessedCount = l.ProcessedCount,
                    ErrorCount = l.ErrorCount,
                    ErrorDetails = l.ErrorDetails
                })
                .ToListAsync();

            return Results.Ok(new
            {
                items,
                pageNumber,
                pageSize,
                totalCount,
                totalPages = (int)Math.Ceiling(totalCount / (double)pageSize)
            });
        }
        catch (Exception ex)
        {
            return Results.BadRequest(new
            {
                title = "Error obteniendo logs del dispositivo",
                detail = ex.Message,
                status = StatusCodes.Status400BadRequest
            });
        }
    }

    public async Task<IResult> GetUnmatchedLogs(
        IApplicationDbContext context,
        IUser currentUserService,
        IRolePermissionService roles,
        IAppLogger logger,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] bool? resolved = null,
        [FromQuery] string? reason = null,
        [FromQuery] Guid? deviceId = null)
    {
        try
        {
            logger.LogInformation("Getting unmatched device logs", typeof(DeviceManagement));

            // Validate authentication
            var currentUserId = currentUserService.PersonaId;
            if (string.IsNullOrEmpty(currentUserId) || !Guid.TryParse(currentUserId, out var currentUserGuid))
            {
                return Results.Unauthorized();
            }

            var currentPersona = await context.Personas
                .FirstOrDefaultAsync(p => p.PersonaId == currentUserGuid);

            if (currentPersona == null)
            {
                return Results.Unauthorized();
            }

            // Mismo criterio que el resto del grupo: los logs del reloj son las marcas crudas de
            // TODA la nomina. Va a mano y no con [Authorize] porque este endpoint no pasa por
            // MediatR: se resuelve inline, asi que no hay Query sobre la cual poner el atributo.
            if (!await roles.HasAnyRoleAsync(currentUserGuid, "ADMIN", "SUPER_ADMIN"))
            {
                return Results.Problem(
                    statusCode: StatusCodes.Status403Forbidden,
                    title: "Forbidden",
                    detail: "Solo administradores pueden ver los logs de dispositivos");
            }

            // Query unmatched logs filtered by tenant
            var query = context.UnmatchedDeviceLogs.AsQueryable();

            if (currentPersona.TenantId != null)
            {
                query = query.Where(l => l.TenantId == currentPersona.TenantId);
            }

            if (resolved.HasValue)
            {
                query = query.Where(l => l.Resolved == resolved.Value);
            }

            if (!string.IsNullOrWhiteSpace(reason))
            {
                query = query.Where(l => l.Reason == reason);
            }

            if (deviceId.HasValue)
            {
                query = query.Where(l => l.DeviceId == deviceId.Value);
            }

            var totalCount = await query.CountAsync();

            var items = await query
                .OrderByDescending(l => l.CreatedAt)
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .Select(l => new UnmatchedDeviceLogDto
                {
                    UnmatchedDeviceLogId = l.UnmatchedDeviceLogId,
                    DeviceSerialNumber = l.DeviceSerialNumber,
                    DeviceId = l.DeviceId,
                    Pin = l.Pin,
                    DeviceTimestamp = l.DeviceTimestamp,
                    RawLine = l.RawLine,
                    Reason = l.Reason,
                    Resolved = l.Resolved,
                    ResolvedAt = l.ResolvedAt,
                    ResolvedPersonaId = l.ResolvedPersonaId,
                    CreatedAt = l.CreatedAt
                })
                .ToListAsync();

            return Results.Ok(new
            {
                items,
                pageNumber,
                pageSize,
                totalCount,
                totalPages = (int)Math.Ceiling(totalCount / (double)pageSize)
            });
        }
        catch (Exception ex)
        {
            return Results.BadRequest(new
            {
                title = "Error obteniendo logs no coincidentes",
                detail = ex.Message,
                status = StatusCodes.Status400BadRequest
            });
        }
    }
}
