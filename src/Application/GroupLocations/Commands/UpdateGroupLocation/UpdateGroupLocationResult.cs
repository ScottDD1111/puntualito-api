namespace CleanArchitecture.Application.GroupLocations.Commands.UpdateGroupLocation;

public class UpdateGroupLocationResult
{
    public bool IsSuccess { get; set; }
    public string? ErrorMessage { get; set; }

    public static UpdateGroupLocationResult Success() => new()
    {
        IsSuccess = true
    };

    public static UpdateGroupLocationResult Failure(string errorMessage) => new()
    {
        IsSuccess = false,
        ErrorMessage = errorMessage
    };
}
