namespace CleanArchitecture.Application.Features.Groups.Commands.BulkCreatePersons;

public class PersonCreationResult
{
    public bool IsSuccess { get; set; }
    public int RowNumber { get; set; }
    public string DocumentNumber { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string? ErrorMessage { get; set; }
    public Guid? PersonId { get; set; }
    
    // Nuevas propiedades para User creation tracking
    public bool UserCreationAttempted { get; set; }
    public bool UserCreatedSuccessfully { get; set; }
    public Guid? UserId { get; set; }
    public string? UserCreationError { get; set; }

    public static PersonCreationResult Success(int rowNumber, string documentNumber, string fullName, Guid personId)
    {
        return new PersonCreationResult
        {
            IsSuccess = true,
            RowNumber = rowNumber,
            DocumentNumber = documentNumber,
            FullName = fullName,
            PersonId = personId,
            UserCreationAttempted = false,
            UserCreatedSuccessfully = false
        };
    }

    public static PersonCreationResult SuccessWithUser(int rowNumber, string documentNumber, string fullName, 
        Guid personId, Guid userId)
    {
        return new PersonCreationResult
        {
            IsSuccess = true,
            RowNumber = rowNumber,
            DocumentNumber = documentNumber,
            FullName = fullName,
            PersonId = personId,
            UserCreationAttempted = true,
            UserCreatedSuccessfully = true,
            UserId = userId
        };
    }

    public static PersonCreationResult SuccessPersonButUserFailed(int rowNumber, string documentNumber, string fullName, 
        Guid personId, string userError)
    {
        return new PersonCreationResult
        {
            IsSuccess = true, // Person fue creada exitosamente
            RowNumber = rowNumber,
            DocumentNumber = documentNumber,
            FullName = fullName,
            PersonId = personId,
            UserCreationAttempted = true,
            UserCreatedSuccessfully = false,
            UserCreationError = userError
        };
    }

    public static PersonCreationResult Failure(int rowNumber, string documentNumber, string fullName, string errorMessage)
    {
        return new PersonCreationResult
        {
            IsSuccess = false,
            RowNumber = rowNumber,
            DocumentNumber = documentNumber,
            FullName = fullName,
            ErrorMessage = errorMessage,
            UserCreationAttempted = false,
            UserCreatedSuccessfully = false
        };
    }
}
