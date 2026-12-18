namespace CleanArchitecture.Application.Features.Groups.Commands.BulkCreatePersons;

public class BulkCreatePersonsResult
{
    public bool IsSuccess { get; set; }
    public string? ErrorMessage { get; set; }
    public List<PersonCreationResult> Results { get; set; } = new();
    public int SuccessCount { get; set; }

    public static BulkCreatePersonsResult Success(List<PersonCreationResult> results, int successCount)
    {
        return new BulkCreatePersonsResult
        {
            IsSuccess = true,
            Results = results,
            SuccessCount = successCount
        };
    }

    public static BulkCreatePersonsResult Failure(string errorMessage)
    {
        return new BulkCreatePersonsResult
        {
            IsSuccess = false,
            ErrorMessage = errorMessage,
            Results = new List<PersonCreationResult>()
        };
    }
}

