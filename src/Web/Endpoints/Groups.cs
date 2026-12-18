using System.ComponentModel.DataAnnotations;
using CleanArchitecture.Application.Common.Models;
using CleanArchitecture.Application.Features.Groups.Commands.CreateGroup;
using CleanArchitecture.Application.Features.Groups.Commands.UpdateGroup;
using CleanArchitecture.Application.Features.Groups.Commands.DeleteGroup;
using CleanArchitecture.Application.Features.Groups.Commands.BulkCreatePersons;
using CleanArchitecture.Application.Features.Groups.Queries.GetGroupById;
using CleanArchitecture.Application.Features.Groups.Queries.GetGroupsByTenant;
using CleanArchitecture.Application.Features.Groups.Queries.GetGroupPersons;
using CleanArchitecture.Application.Features.Groups.Queries.GetGroupAttendances;
using Microsoft.AspNetCore.Mvc;
using CleanArchitecture.Application.Groups.Dtos;
using CleanArchitecture.Application.Groups.Queries.GetGroupPersonProfiles;
using Microsoft.AspNetCore.Http.HttpResults;
using System.Security.Claims;
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Features.Groups.Queries.GetGroupConfig;
using CleanArchitecture.Application.Features.Groups.Queries.GetAvailableModes;
using CleanArchitecture.Application.GroupLocations.Commands.CreateGroupLocation;
using CleanArchitecture.Application.GroupLocations.Commands.UpdateGroupLocation;
using CleanArchitecture.Application.GroupLocations.Commands.DeleteGroupLocation;
using CleanArchitecture.Application.GroupLocations.Queries.GetGroupLocations;

namespace CleanArchitecture.Web.Endpoints;
public class Groups : EndpointGroupBase
{
    public override void Map(WebApplication app)
    {
        var authGroup = app.MapGroup(this).RequireAuthorization();

        authGroup.MapPost(CreateGroup, "");
        authGroup.MapPut(UpdateGroup, "{id:guid}");
        authGroup.MapDelete(DeleteGroup, "{id:guid}");
        authGroup.MapGet(GetGroupsByTenant, "tenant");
        authGroup.MapGet(GetGroupById, "{id:guid}");
        authGroup.MapGet(GetGroupPersons, "{id:guid}/persons");
        authGroup.MapGet(GetGroupAttendances, "{id:guid}/attendances");
        authGroup.MapPost("persons/bulk", BulkCreatePersons).DisableAntiforgery();

        authGroup.MapGet(GetAvailableModes, "tenant/available-modes");

        authGroup.MapGet(GetGroupConfig, "{id:guid}/config");

        // Endpoints de ubicaciones (locations)
        authGroup.MapGet(GetGroupLocations, "{id:guid}/locations");
        authGroup.MapPost(CreateGroupLocation, "{id:guid}/locations");
        authGroup.MapPut(UpdateGroupLocation, "{groupId:guid}/locations/{locationId:guid}");
        authGroup.MapDelete(DeleteGroupLocation, "{groupId:guid}/locations/{locationId:guid}");

        // SACADO el 2026-10-12: habia un GET public/tenant con AllowAnonymous que, sin
        // ningun token, devolvia la lista completa de grupos de CUALQUIER empresa con solo
        // nombrar su tenantId —ids, nombres, tipos, modos y los ids de director y lider—.
        // Verificado en vivo. Y encima entregaba los groupId, que son justo lo que hacian
        // falta para explotar las otras fugas de este mismo archivo.
        //
        // No lo llamaba NADIE: ni el movil, ni el frontend, ni el simulador. Si alguna vez
        // hace falta una vista publica de grupos, que nazca con su propio criterio de que
        // puede ver un anonimo, no reusando la consulta interna entera.

        app.MapGet("/{groupId}/persons/profiles", GetGroupPersonProfiles)
            .WithSummary("Descargar perfiles de personas del grupo (solo LEADER del grupo)")
            .WithDescription("Permite al LEADER descargar los perfiles con fotos de las personas de SU grupo asignado")
            .Produces<GroupPersonProfilesResult>()
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);
    }

    public async Task<IResult> GetAvailableModes(ISender sender)
    {
        try
        {
            var query = new GetAvailableModesQuery();
            var result = await sender.Send(query);

            if (result.Success)
            {
                return Results.Ok(result);
            }

            return Results.BadRequest(new
            {
                title = "Error obteniendo modos disponibles",
                detail = result.ErrorMessage,
                status = StatusCodes.Status400BadRequest
            });
        }
        catch (Exception ex)
        {
            return Results.BadRequest(new
            {
                title = "Error obteniendo modos disponibles",
                detail = ex.Message,
                status = StatusCodes.Status400BadRequest
            });
        }
    }

    public async Task<IResult> GetGroupConfig(ISender sender, Guid id)
    {
        try
        {
            var query = new GetGroupConfigQuery(id);
            var result = await sender.Send(query);

            return Results.Ok(result);
        }
        catch (NotFoundException)
        {
            return Results.NotFound(new
            {
                title = "Grupo no encontrado",
                detail = $"El grupo con ID {id} no existe",
                status = StatusCodes.Status404NotFound
            });
        }
        catch (Exception ex)
        {
            return Results.BadRequest(new
            {
                title = "Error obteniendo configuración del grupo",
                detail = ex.Message,
                status = StatusCodes.Status400BadRequest
            });
        }
    }

    public async Task<IResult> CreateGroup(ISender sender, [FromBody] CreateGroupCommand command)
    {
        var result = await sender.Send(command);
        if (result.IsSuccess)
        {
            return Results.Created($"/api/groups/{result.GroupId}", result);
        }
        return Results.BadRequest(new
        {
            title = "Error al crear grupo",
            detail = result.ErrorMessage,
            status = StatusCodes.Status400BadRequest
        });
    }

    public async Task<IResult> UpdateGroup(
        ISender sender,
        Guid id,
        [FromBody] UpdateGroupCommand command)
    {
        if (id != command.GroupId)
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
            title = "Error al actualizar grupo",
            detail = result.ErrorMessage,
            status = StatusCodes.Status400BadRequest
        });
    }

    public async Task<IResult> DeleteGroup(ISender sender, Guid id)
    {
        var command = new DeleteGroupCommand(id);
        var result = await sender.Send(command);

        if (result.IsSuccess)
        {
            return Results.Ok(new
            {
                success = true,
                message = "Grupo eliminado exitosamente",
                groupId = result.GroupId
            });
        }

        return Results.BadRequest(new
        {
            title = "Error al eliminar grupo",
            detail = result.ErrorMessage,
            status = StatusCodes.Status400BadRequest
        });
    }

    public async Task<IResult> GetGroupById(ISender sender, Guid id)
    {
        try
        {
            var query = new GetGroupByIdQuery(id);
            var result = await sender.Send(query);
            return Results.Ok(result);
        }
        catch (NotFoundException)
        {
            return Results.NotFound(new
            {
                title = "Grupo no encontrado",
                detail = $"El grupo con ID {id} no existe",
                status = StatusCodes.Status404NotFound
            });
        }
        catch (Exception ex)
        {
            return Results.BadRequest(new
            {
                title = "Error obteniendo grupo",
                detail = ex.Message,
                status = StatusCodes.Status400BadRequest
            });
        }
    }

    public async Task<IResult> GetGroupPersons(
        ISender sender,
        Guid id,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 10,
        [FromQuery] string? searchTerm = null,
        [FromQuery] bool? isActive = null)
    {
        try
        {
            var query = new GetGroupPersonsQuery(
                id,
                pageNumber,
                pageSize,
                searchTerm,
                isActive
            );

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
        catch (Exception ex)
        {
            return Results.BadRequest(new
            {
                title = "Error obteniendo personas del grupo",
                detail = ex.Message,
                status = StatusCodes.Status400BadRequest
            });
        }
    }

    public async Task<IResult> GetGroupAttendances(ISender sender, Guid id)
    {
        try
        {
            var query = new GetGroupAttendancesQuery(id);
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
    }

    public async Task<IResult> GetGroupsByTenant(
        ISender sender,
        [FromQuery] bool onlyActive = true,
        [FromQuery] string? searchTerm = null,
        [FromQuery] string? sortBy = "Name",
        [FromQuery] string? sortDirection = "ASC")
    {
        try
        {
            var query = new GetGroupsByTenantQuery
            {
                OnlyActive = onlyActive,
                SearchTerm = searchTerm,
                SortBy = sortBy,
                SortDirection = sortDirection
            };

            var result = await sender.Send(query);
            return Results.Ok(result);
        }
        catch (Exception ex)
        {
            return Results.BadRequest(new
            {
                title = "Error obteniendo grupos",
                detail = ex.Message,
                status = StatusCodes.Status400BadRequest
            });
        }
    }


    public async Task<IResult> BulkCreatePersons(
        ISender sender,
        IFormFile excelFile,
        bool overwriteExisting = false)
    {
        try
        {
            // Validaciones del archivo
            if (excelFile == null || excelFile.Length == 0)
            {
                return Results.BadRequest(new
                {
                    title = "Archivo requerido",
                    detail = "Debe proporcionar un archivo Excel o CSV válido", // ✅ ACTUALIZADO
                    status = StatusCodes.Status400BadRequest
                });
            }

            var allowedExtensions = new[] { ".xlsx", ".xls", ".csv" };
            var fileExtension = Path.GetExtension(excelFile.FileName).ToLowerInvariant();
            if (!allowedExtensions.Contains(fileExtension))
            {
                return Results.BadRequest(new
                {
                    title = "Formato de archivo inválido",
                    detail = "Solo se permiten archivos Excel (.xlsx, .xls) o CSV (.csv)", // ✅ ACTUALIZADO
                    status = StatusCodes.Status400BadRequest
                });
            }

            const long maxFileSize = 10 * 1024 * 1024; // 10MB
            if (excelFile.Length > maxFileSize)
            {
                return Results.BadRequest(new
                {
                    title = "Archivo muy grande",
                    detail = "El archivo no puede superar los 10MB",
                    status = StatusCodes.Status400BadRequest
                });
            }

            // Crear FileUpload
            var fileUpload = new FileUpload
            {
                FileName = excelFile.FileName,
                Stream = excelFile.OpenReadStream(),
                ContentType = excelFile.ContentType,
                Length = excelFile.Length
            };

            // Comando simple - el handler obtiene usuario desde _currentUserService
            var command = new BulkCreatePersonsCommand
            {
                ExcelFile = fileUpload,
                OverwriteExisting = overwriteExisting
            };

            var result = await sender.Send(command);

            if (result.IsSuccess)
            {
                var usersAttempted = result.Results.Count(r => r.UserCreationAttempted);
                var usersCreated = result.Results.Count(r => r.UserCreatedSuccessfully);
                var usersFailedButPersonCreated = result.Results.Count(r => r.UserCreationAttempted && !r.UserCreatedSuccessfully);

                return Results.Ok(new
                {
                    success = true,
                    message = $"Proceso completado. {result.SuccessCount} personas procesadas exitosamente de {result.Results.Count} registros totales",
                    personsProcessed = result.Results.Count,
                    personsCreated = result.SuccessCount,
                    personsFailed = result.Results.Count - result.SuccessCount,
                    usersAttempted = usersAttempted,
                    usersCreated = usersCreated,
                    usersFailedButPersonCreated = usersFailedButPersonCreated,
                    results = result.Results.Select(r => new
                    {
                        rowNumber = r.RowNumber,
                        documentNumber = r.DocumentNumber,
                        fullName = r.FullName,
                        personSuccess = r.IsSuccess,
                        personId = r.PersonId,
                        personErrorMessage = r.ErrorMessage,
                        userCreationAttempted = r.UserCreationAttempted,
                        userCreatedSuccessfully = r.UserCreatedSuccessfully,
                        userId = r.UserId,
                        userCreationError = r.UserCreationError,
                    })
                });
            }
            else
            {
                return Results.BadRequest(new
                {
                    title = "Error procesando archivo",
                    detail = result.ErrorMessage,
                    status = StatusCodes.Status400BadRequest,
                    results = result.Results
                });
            }
        }
        catch (UnauthorizedAccessException)
        {
            return Results.Problem(
                title: "Acceso denegado",
                detail: "Solo los DIRECTORES pueden importar personas, y únicamente a su grupo asignado",
                statusCode: StatusCodes.Status403Forbidden
            );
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
        catch (Exception)
        {
            return Results.Problem(
                title: "Error interno del servidor",
                detail: "Ocurrió un error inesperado al procesar la solicitud",
                statusCode: StatusCodes.Status500InternalServerError
            );
        }
    }

    private static async Task<Results<Ok<GroupPersonProfilesResult>, BadRequest<string>>>
        GetGroupPersonProfiles(
            Guid groupId,
            ClaimsPrincipal user,
            ISender sender)
    {
        var userIdClaim = user.FindFirst("uid") ?? user.FindFirst(ClaimTypes.NameIdentifier);
        if (userIdClaim == null || !Guid.TryParse(userIdClaim.Value, out var userId))
        {
            var errorResult = GroupPersonProfilesResult.Failure("Usuario no identificado en token JWT");
            return TypedResults.Ok(errorResult);
        }

        var query = new GetGroupPersonProfilesQuery
        {
            GroupId = groupId,
            RequestingUserId = userId
        };

        var result = await sender.Send(query);

        return TypedResults.Ok(result);
    }

    // ==================== ENDPOINTS DE LOCATIONS ====================

    public async Task<IResult> GetGroupLocations(
        ISender sender,
        Guid id,
        [FromQuery] bool? onlyActive = null)
    {
        try
        {
            var query = new GetGroupLocationsQuery(id, onlyActive);
            var result = await sender.Send(query);

            if (result.IsSuccess)
            {
                return Results.Ok(result);
            }

            return Results.BadRequest(new
            {
                title = "Error obteniendo ubicaciones",
                detail = result.ErrorMessage,
                status = StatusCodes.Status400BadRequest
            });
        }
        catch (Exception ex)
        {
            return Results.BadRequest(new
            {
                title = "Error obteniendo ubicaciones",
                detail = ex.Message,
                status = StatusCodes.Status400BadRequest
            });
        }
    }

    public async Task<IResult> CreateGroupLocation(
        ISender sender,
        Guid id,
        [FromBody] CreateGroupLocationCommand command)
    {
        try
        {
            // Asegurar que el GroupId del comando coincida con la ruta
            command.GroupId = id;

            var result = await sender.Send(command);

            if (result.IsSuccess)
            {
                return Results.Created($"/api/groups/{id}/locations/{result.LocationId}", result);
            }

            return Results.BadRequest(new
            {
                title = "Error al crear ubicación",
                detail = result.ErrorMessage,
                status = StatusCodes.Status400BadRequest
            });
        }
        catch (Exception ex)
        {
            return Results.BadRequest(new
            {
                title = "Error al crear ubicación",
                detail = ex.Message,
                status = StatusCodes.Status400BadRequest
            });
        }
    }

    public async Task<IResult> UpdateGroupLocation(
        ISender sender,
        Guid groupId,
        Guid locationId,
        [FromBody] UpdateGroupLocationCommand command)
    {
        try
        {
            // Validar que los IDs de la ruta coincidan con el comando
            if (groupId != command.GroupId || locationId != command.LocationId)
            {
                return Results.BadRequest(new
                {
                    title = "IDs no coinciden",
                    detail = "Los IDs de la ruta no coinciden con los del cuerpo de la solicitud",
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
                title = "Error al actualizar ubicación",
                detail = result.ErrorMessage,
                status = StatusCodes.Status400BadRequest
            });
        }
        catch (Exception ex)
        {
            return Results.BadRequest(new
            {
                title = "Error al actualizar ubicación",
                detail = ex.Message,
                status = StatusCodes.Status400BadRequest
            });
        }
    }

    public async Task<IResult> DeleteGroupLocation(
        ISender sender,
        Guid groupId,
        Guid locationId)
    {
        try
        {
            var command = new DeleteGroupLocationCommand(groupId, locationId);
            var result = await sender.Send(command);

            if (result.IsSuccess)
            {
                return Results.Ok(new
                {
                    success = true,
                    message = "Ubicación eliminada exitosamente"
                });
            }

            return Results.BadRequest(new
            {
                title = "Error al eliminar ubicación",
                detail = result.ErrorMessage,
                status = StatusCodes.Status400BadRequest
            });
        }
        catch (Exception ex)
        {
            return Results.BadRequest(new
            {
                title = "Error al eliminar ubicación",
                detail = ex.Message,
                status = StatusCodes.Status400BadRequest
            });
        }
    }
}
