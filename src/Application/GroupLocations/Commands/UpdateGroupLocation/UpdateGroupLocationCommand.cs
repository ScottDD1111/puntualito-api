using MediatR;

namespace CleanArchitecture.Application.GroupLocations.Commands.UpdateGroupLocation;

public class UpdateGroupLocationCommand : IRequest<UpdateGroupLocationResult>
{
    public Guid LocationId { get; set; }
    public Guid GroupId { get; set; }
    public required string Name { get; set; }
    public string? Description { get; set; }
    public decimal Latitude { get; set; }
    public decimal Longitude { get; set; }
    public int RadiusMeters { get; set; }
    public bool IsActive { get; set; }
    public bool IsDefault { get; set; }
}
