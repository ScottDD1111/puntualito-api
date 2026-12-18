using MediatR;

namespace CleanArchitecture.Application.GroupLocations.Commands.CreateGroupLocation;

public class CreateGroupLocationCommand : IRequest<CreateGroupLocationResult>
{
    public Guid GroupId { get; set; }
    public required string Name { get; set; }
    public string? Description { get; set; }
    public decimal Latitude { get; set; }
    public decimal Longitude { get; set; }
    public int RadiusMeters { get; set; } = 100;
    public bool IsActive { get; set; } = true;
    public bool IsDefault { get; set; } = false;
}
