using MediatR;

namespace CleanArchitecture.Application.GroupLocations.Commands.DeleteGroupLocation;

public class DeleteGroupLocationCommand : IRequest<DeleteGroupLocationResult>
{
    public Guid LocationId { get; set; }
    public Guid GroupId { get; set; }

    public DeleteGroupLocationCommand(Guid groupId, Guid locationId)
    {
        GroupId = groupId;
        LocationId = locationId;
    }
}
