using CleanArchitecture.Application.Features.GroupTypes.Commands.CreateGroupTypeDefinition;
using CleanArchitecture.Application.Features.GroupTypes.Queries.GetGroupTypeDefinitions;
using Microsoft.AspNetCore.Mvc;

namespace CleanArchitecture.Web.Endpoints;

public class GroupTypes : EndpointGroupBase
{
    public override void Map(WebApplication app)
    {
        app.MapGroup(this)
            .AllowAnonymous() // 👈 público
            .MapPost(CreateGroupTypeDefinition, "")
            .MapGet(GetGroupTypeDefinitions, "");
    }

    public async Task<IResult> CreateGroupTypeDefinition(ISender sender, [FromBody] CreateGroupTypeDefinitionCommand command)
    {
        try
        {
            var result = await sender.Send(command);
            if (result.IsSuccess)
            {
                return Results.Created($"/api/group-types/{result.GroupTypeDefinitionId}", result);
            }
            return Results.BadRequest(new
            {
                title = "Error al crear tipo de grupo",
                detail = result.Message,
                status = StatusCodes.Status400BadRequest
            });
        }
        catch (Exception ex)
        {
            return Results.BadRequest(new
            {
                title = "Error interno",
                detail = ex.Message,
                status = StatusCodes.Status400BadRequest
            });
        }
    }

    public async Task<IResult> GetGroupTypeDefinitions(
        ISender sender,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 10,
        [FromQuery] bool onlyActive = true,
        [FromQuery] bool includeSystemDefaults = true,
        [FromQuery] string? searchTerm = null,
        [FromQuery] string? sortBy = "DisplayName",
        [FromQuery] string? sortDirection = "ASC")
    {
        try
        {
            var query = new GetGroupTypeDefinitionsQuery
            {
                PageNumber = pageNumber,
                PageSize = pageSize,
                OnlyActive = onlyActive,
                IncludeSystemDefaults = includeSystemDefaults,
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
                title = "Error obteniendo tipos de grupo",
                detail = ex.Message,
                status = StatusCodes.Status400BadRequest
            });
        }
    }
}
