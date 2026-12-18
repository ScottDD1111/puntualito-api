using CleanArchitecture.Application.Features.Groups.Queries.GetGroupsByTenant;

namespace CleanArchitecture.Application.Features.Groups.Commands.CreateGroup;

public class CreateGroupResult
{
    public bool IsSuccess { get; }
    public string ErrorMessage { get; }
    public Guid? GroupId { get; }
    public GroupDetailsDto? GroupDetails { get; }

    private CreateGroupResult(bool isSuccess, string errorMessage, Guid? groupId, GroupDetailsDto? groupDetails)
    {
        IsSuccess = isSuccess;
        ErrorMessage = errorMessage;
        GroupId = groupId;
        GroupDetails = groupDetails;
    }

    public static CreateGroupResult Success(Guid groupId, GroupDetailsDto groupDetails)
    {
        return new CreateGroupResult(true, string.Empty, groupId, groupDetails);
    }

    public static CreateGroupResult Failure(string errorMessage)
    {
        return new CreateGroupResult(false, errorMessage, null, null);
    }
}
