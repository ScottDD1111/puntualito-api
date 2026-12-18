namespace CleanArchitecture.Application.GroupLocations.Commands.DeleteGroupLocation;

public class DeleteGroupLocationResult
{
    public bool IsSuccess { get; set; }
    public string? ErrorMessage { get; set; }

    public static DeleteGroupLocationResult Success() => new()
    {
        IsSuccess = true
    };

    public static DeleteGroupLocationResult Failure(string errorMessage) => new()
    {
        IsSuccess = false,
        ErrorMessage = errorMessage
    };
}
