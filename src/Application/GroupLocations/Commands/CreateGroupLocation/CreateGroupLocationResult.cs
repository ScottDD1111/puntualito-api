namespace CleanArchitecture.Application.GroupLocations.Commands.CreateGroupLocation;

public class CreateGroupLocationResult
{
    public bool IsSuccess { get; set; }
    public Guid? LocationId { get; set; }
    public string? ErrorMessage { get; set; }

    public static CreateGroupLocationResult Success(Guid locationId) => new()
    {
        IsSuccess = true,
        LocationId = locationId
    };

    public static CreateGroupLocationResult Failure(string errorMessage) => new()
    {
        IsSuccess = false,
        ErrorMessage = errorMessage
    };
}
