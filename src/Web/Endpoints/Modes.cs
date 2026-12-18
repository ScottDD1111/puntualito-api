using CleanArchitecture.Application.Features.Modes.Queries.GetModes;
using CleanArchitecture.Application.Modes.Dtos;

namespace CleanArchitecture.Web.Endpoints;

public class Modes : EndpointGroupBase
{
    public override void Map(WebApplication app)
    {
        app.MapGroup(this)
            .MapGet(GetModes);
    }

    public async Task<List<ModeDto>> GetModes(
        ISender sender,
        [AsParameters] GetModesQuery query)
    {
        return await sender.Send(query);
    }
}
