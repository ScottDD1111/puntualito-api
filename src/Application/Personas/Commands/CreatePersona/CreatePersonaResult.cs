using CleanArchitecture.Application.Personas.Dtos;

namespace CleanArchitecture.Application.Personas.Commands.CreatePersona;

public class CreatePersonaResult
{
    public bool IsSuccess { get; private set; }
    public string? ErrorMessage { get; private set; }
    public Guid? PersonaId { get; private set; }
    public PersonaDto? PersonaDetails { get; private set; }

    public static CreatePersonaResult Success(Guid personaId, PersonaDto details)
    {
        return new CreatePersonaResult
        {
            IsSuccess = true,
            PersonaId = personaId,
            PersonaDetails = details
        };
    }

    public static CreatePersonaResult Failure(string errorMessage)
    {
        return new CreatePersonaResult
        {
            IsSuccess = false,
            ErrorMessage = errorMessage
        };
    }
}
