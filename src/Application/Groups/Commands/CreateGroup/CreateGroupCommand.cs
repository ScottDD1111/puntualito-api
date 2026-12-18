using MediatR;

namespace CleanArchitecture.Application.Features.Groups.Commands.CreateGroup;

public class CreateGroupCommand : IRequest<CreateGroupResult>
{
    public Guid? TenantId { get; set; }
    public required string Name { get; set; }
    public Guid GroupTypeDefinitionId { get; set; }
    public Guid? ParentGroupId { get; set; }
    public Guid? LeaderPersonaId { get; set; }
    public required Guid DirectorPersonaId { get; set; }
    public string? ModeKey { get; set; }
    public bool IsActive { get; set; } = true;
}
