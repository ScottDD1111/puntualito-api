using CleanArchitecture.Application.GroupLocations.Dtos;
using MediatR;

namespace CleanArchitecture.Application.GroupLocations.Queries.GetGroupLocations;

public class GetGroupLocationsQuery : IRequest<GetGroupLocationsResult>
{
    public Guid GroupId { get; set; }
    public bool? OnlyActive { get; set; }

    public GetGroupLocationsQuery(Guid groupId, bool? onlyActive = null)
    {
        GroupId = groupId;
        OnlyActive = onlyActive;
    }
}

public class GetGroupLocationsResult
{
    public bool IsSuccess { get; set; }
    public List<GroupLocationDto> Locations { get; set; } = new();
    public string? ErrorMessage { get; set; }

    public static GetGroupLocationsResult Success(List<GroupLocationDto> locations) => new()
    {
        IsSuccess = true,
        Locations = locations
    };

    public static GetGroupLocationsResult Failure(string errorMessage) => new()
    {
        IsSuccess = false,
        ErrorMessage = errorMessage
    };
}
