namespace CleanArchitecture.Application.Features.GroupTypes.Commands.CreateGroupTypeDefinition;

public class CreateGroupTypeDefinitionCommand : IRequest<CreateGroupTypeDefinitionResult>
{
    public required string TypeKey { get; set; }
    public required string DisplayName { get; set; }
    public string? Description { get; set; }
    public string? Color { get; set; } = "#3B82F6";
    public string? Icon { get; set; } = "users";
    public bool IsActive { get; set; } = true;
}
