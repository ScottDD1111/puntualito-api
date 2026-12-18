// src/Application/Features/Groups/Commands/UpdateGroup/UpdateGroupResult.cs
using CleanArchitecture.Application.Groups.Dtos;

namespace CleanArchitecture.Application.Features.Groups.Commands.UpdateGroup;

public class UpdateGroupResult
{
    public bool IsSuccess { get; set; }
    public string? ErrorMessage { get; set; }
    public Guid GroupId { get; set; }
    public GroupDetailsDto? GroupDetails { get; set; }

    public static UpdateGroupResult Success(Guid groupId, GroupDetailsDto details)
    {
        return new UpdateGroupResult
        {
            IsSuccess = true,
            GroupId = groupId,
            GroupDetails = details
        };
    }

    public static UpdateGroupResult Failure(string errorMessage)
    {
        return new UpdateGroupResult
        {
            IsSuccess = false,
            ErrorMessage = errorMessage
        };
    }
}
