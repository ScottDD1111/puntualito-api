using CleanArchitecture.Application.EmployeeCategories;
using CleanArchitecture.Application.EmployeeCategories.Commands.CreateEmployeeCategory;
using CleanArchitecture.Application.EmployeeCategories.Commands.UpdateEmployeeCategory;
using CleanArchitecture.Application.EmployeeCategories.Commands.DeleteEmployeeCategory;
using CleanArchitecture.Application.EmployeeCategories.Queries;
using CleanArchitecture.Domain.Enums;
using Microsoft.AspNetCore.Mvc;

namespace CleanArchitecture.Web.Endpoints;

public class EmployeeCategories : EndpointGroupBase
{
    public override void Map(WebApplication app)
    {
        // Las categorias de empleado son parte de los costos laborales.
        var authGroup = app.MapGroup(this)
            .RequireAuthorization()
            .RequireFeature(TenantFeature.LaborCosts);

        authGroup.MapGet(GetEmployeeCategories, "");
        authGroup.MapGet(GetEmployeeCategoriesSelect, "select");
        authGroup.MapGet(GetEmployeeCategoryById, "{id:guid}");
        authGroup.MapPost(CreateEmployeeCategory, "");
        authGroup.MapPut(UpdateEmployeeCategory, "{id:guid}");
        authGroup.MapDelete(DeleteEmployeeCategory, "{id:guid}");
    }

    public async Task<IResult> GetEmployeeCategories(
        ISender sender,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 50,
        [FromQuery] bool? isActive = null,
        [FromQuery] string? searchTerm = null)
    {
        try
        {
            var query = new GetEmployeeCategoriesQuery
            {
                PageNumber = pageNumber,
                PageSize = pageSize,
                IsActive = isActive,
                SearchTerm = searchTerm
            };

            var result = await sender.Send(query);
            return Results.Ok(result);
        }
        catch (Exception ex)
        {
            return Results.BadRequest(new
            {
                title = "Error obteniendo categorías de empleados",
                detail = ex.Message,
                status = StatusCodes.Status400BadRequest
            });
        }
    }

    public async Task<IResult> GetEmployeeCategoriesSelect(
        ISender sender,
        [FromQuery] bool onlyActive = true)
    {
        try
        {
            var query = new GetEmployeeCategoriesSelectQuery
            {
                OnlyActive = onlyActive
            };

            var result = await sender.Send(query);
            return Results.Ok(result);
        }
        catch (Exception ex)
        {
            return Results.BadRequest(new
            {
                title = "Error obteniendo categorías",
                detail = ex.Message,
                status = StatusCodes.Status400BadRequest
            });
        }
    }

    public async Task<IResult> GetEmployeeCategoryById(ISender sender, Guid id)
    {
        try
        {
            var query = new GetEmployeeCategoryByIdQuery { EmployeeCategoryId = id };
            var result = await sender.Send(query);

            if (result == null)
            {
                return Results.NotFound(new
                {
                    title = "Categoría no encontrada",
                    detail = $"La categoría con ID {id} no existe",
                    status = StatusCodes.Status404NotFound
                });
            }

            return Results.Ok(result);
        }
        catch (Exception ex)
        {
            return Results.BadRequest(new
            {
                title = "Error obteniendo categoría",
                detail = ex.Message,
                status = StatusCodes.Status400BadRequest
            });
        }
    }

    public async Task<IResult> CreateEmployeeCategory(
        ISender sender,
        [FromBody] CreateEmployeeCategoryCommand command)
    {
        var result = await sender.Send(command);

        if (result.IsSuccess)
        {
            return Results.Created($"/api/employee-categories/{result.EmployeeCategoryId}", result);
        }

        return Results.BadRequest(new
        {
            title = "Error al crear categoría",
            detail = result.ErrorMessage,
            status = StatusCodes.Status400BadRequest
        });
    }

    public async Task<IResult> UpdateEmployeeCategory(
        ISender sender,
        Guid id,
        [FromBody] UpdateEmployeeCategoryCommand command)
    {
        if (id != command.EmployeeCategoryId)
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
            title = "Error al actualizar categoría",
            detail = result.ErrorMessage,
            status = StatusCodes.Status400BadRequest
        });
    }

    public async Task<IResult> DeleteEmployeeCategory(ISender sender, Guid id)
    {
        var command = new DeleteEmployeeCategoryCommand { EmployeeCategoryId = id };
        var result = await sender.Send(command);

        if (result.IsSuccess)
        {
            return Results.Ok(new
            {
                success = true,
                message = "Categoría eliminada exitosamente"
            });
        }

        return Results.BadRequest(new
        {
            title = "Error al eliminar categoría",
            detail = result.ErrorMessage,
            status = StatusCodes.Status400BadRequest
        });
    }
}
