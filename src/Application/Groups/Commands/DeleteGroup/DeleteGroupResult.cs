namespace CleanArchitecture.Application.Features.Groups.Commands.DeleteGroup;

public class DeleteGroupResult
{
    public bool IsSuccess { get; private set; }
    public string? ErrorMessage { get; private set; }
    public Guid GroupId { get; private set; }

    public static DeleteGroupResult Success(Guid groupId) => new()
    {
        IsSuccess = true,
        GroupId = groupId
    };

    public static DeleteGroupResult Failure(string errorMessage) => new()
    {
        IsSuccess = false,
        ErrorMessage = errorMessage
    };
}
