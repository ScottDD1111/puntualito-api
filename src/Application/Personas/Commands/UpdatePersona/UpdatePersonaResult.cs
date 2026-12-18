using CleanArchitecture.Application.Personas.Dtos;

namespace CleanArchitecture.Application.Personas.Commands.UpdatePersona;

public class UpdatePersonaResult
{
    public bool IsSuccess { get; private set; }
    public string? ErrorMessage { get; private set; }
    public PersonaDto? PersonaDetails { get; private set; }

    public static UpdatePersonaResult Success(PersonaDto details)
    {
        return new UpdatePersonaResult
        {
            IsSuccess = true,
            PersonaDetails = details
        };
    }

    public static UpdatePersonaResult Failure(string errorMessage)
    {
        return new UpdatePersonaResult
        {
            IsSuccess = false,
            ErrorMessage = errorMessage
        };
    }
}
