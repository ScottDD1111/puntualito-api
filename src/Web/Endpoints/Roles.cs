using CleanArchitecture.Application.Features.Roles.Commands.CreateCustomRole;
// TODO: Agregar estas imports cuando tengas los queries
// using CleanArchitecture.Application.Features.Roles.Queries.GetRoles;
// using CleanArchitecture.Application.Features.Roles.Queries.GetRoleById;
using Microsoft.AspNetCore.Mvc;

namespace CleanArchitecture.Web.Endpoints;

public class Roles : EndpointGroupBase
{
    public override void Map(WebApplication app)
    {
        app.MapGroup(this)
            .RequireAuthorization() // Los roles requieren autenticación
            .MapPost(CreateCustomRole, "custom"); // POST /api/roles/custom
            // TODO: Agregar estos cuando tengas los queries
            // .MapGet(GetRoles, "")                    // GET /api/roles
            // .MapGet(GetRoleById, "{id:int}")         // GET /api/roles/{id}
            // .MapGet(GetSystemRoles, "system")        // GET /api/roles/system
            // .MapGet(GetCustomRoles, "custom")        // GET /api/roles/custom
            // .MapDelete(DeleteCustomRole, "custom/{id:int}"); // DELETE /api/roles/custom/{id}
    }

    public async Task<IResult> CreateCustomRole(ISender sender, [FromBody] CreateCustomRoleCommand command)
    {
        try
        {
            var result = await sender.Send(command);

            if (result.Succeeded)
            {
                var response = new
                {
                    roleId = result.RoleId,
                    roleKey = result.RoleKey,
                    message = "Rol personalizado creado exitosamente",
                    warnings = result.Warnings
                };

                return Results.Created($"/api/roles/{result.RoleId}", response);
            }

            return Results.BadRequest(new
            {
                title = "Error al crear rol personalizado",
                detail = result.ErrorMessage,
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
                title = "Error interno al crear rol",
                detail = "Ha ocurrido un error inesperado " + ex.Message,
                status = StatusCodes.Status400BadRequest
            });
        }
    }

    // TODO: Implementar estos endpoints cuando tengas los queries correspondientes

    /*
    public async Task<IResult> GetRoles(
        ISender sender,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 10,
        [FromQuery] string? searchTerm = null,
        [FromQuery] bool? includeCustom = true,
        [FromQuery] bool? includeSystem = true,
        [FromQuery] string? tenantScope = null,
        [FromQuery] string? sortBy = "RoleLevel",
        [FromQuery] string? sortDirection = "ASC")
    {
        try
        {
            var query = new GetRolesQuery
            {
                PageNumber = pageNumber,
                PageSize = pageSize,
                SearchTerm = searchTerm,
                IncludeCustom = includeCustom,
                IncludeSystem = includeSystem,
                TenantScope = tenantScope,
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
                title = "Error obteniendo roles",
                detail = ex.Message,
                status = StatusCodes.Status400BadRequest
            });
        }
    }

    public async Task<IResult> GetRoleById(ISender sender, int id)
    {
        try
        {
            var query = new GetRoleByIdQuery(id);
            var result = await sender.Send(query);

            return Results.Ok(result);
        }
        catch (NotFoundException)
        {
            return Results.NotFound(new
            {
                title = "Rol no encontrado",
                detail = $"El rol con ID {id} no existe",
                status = StatusCodes.Status404NotFound
            });
        }
        catch (UnauthorizedAccessException)
        {
            return Results.Forbid();
        }
        catch (Exception ex)
        {
            return Results.BadRequest(new
            {
                title = "Error obteniendo rol",
                detail = ex.Message,
                status = StatusCodes.Status400BadRequest
            });
        }
    }

    public async Task<IResult> GetSystemRoles(ISender sender)
    {
        try
        {
            var query = new GetSystemRolesQuery();
            var result = await sender.Send(query);
            return Results.Ok(result);
        }
        catch (Exception ex)
        {
            return Results.BadRequest(new
            {
                title = "Error obteniendo roles del sistema",
                detail = ex.Message,
                status = StatusCodes.Status400BadRequest
            });
        }
    }

    public async Task<IResult> GetCustomRoles(
        ISender sender,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 10)
    {
        try
        {
            var query = new GetCustomRolesQuery
            {
                PageNumber = pageNumber,
                PageSize = pageSize
            };

            var result = await sender.Send(query);
            return Results.Ok(result);
        }
        catch (Exception ex)
        {
            return Results.BadRequest(new
            {
                title = "Error obteniendo roles personalizados",
                detail = ex.Message,
                status = StatusCodes.Status400BadRequest
            });
        }
    }

    public async Task<IResult> DeleteCustomRole(ISender sender, int id)
    {
        try
        {
            var command = new DeleteCustomRoleCommand { RoleId = id };
            var result = await sender.Send(command);

            if (result.IsSuccess)
            {
                return Results.Ok(new
                {
                    message = "Rol personalizado eliminado exitosamente"
                });
            }

            return Results.BadRequest(new
            {
                title = "Error al eliminar rol",
                detail = result.ErrorMessage,
                status = StatusCodes.Status400BadRequest
            });
        }
        catch (UnauthorizedAccessException)
        {
            return Results.Forbid();
        }
        catch (NotFoundException)
        {
            return Results.NotFound(new
            {
                title = "Rol no encontrado",
                detail = $"El rol con ID {id} no existe",
                status = StatusCodes.Status404NotFound
            });
        }
        catch (Exception ex)
        {
            return Results.BadRequest(new
            {
                title = "Error eliminando rol",
                detail = "Ha ocurrido un error inesperado",
                status = StatusCodes.Status400BadRequest
            });
        }
    }
    */
}
