namespace CleanArchitecture.Application.Personas.Commands.DeletePersona;

public class DeletePersonaResult
{
    public bool IsSuccess { get; private set; }
    public string? ErrorMessage { get; private set; }
    public Guid? PersonaId { get; private set; }

    public static DeletePersonaResult Success(Guid personaId)
    {
        return new DeletePersonaResult
        {
            IsSuccess = true,
            PersonaId = personaId
        };
    }

    public static DeletePersonaResult Failure(string errorMessage)
    {
        return new DeletePersonaResult
        {
            IsSuccess = false,
            ErrorMessage = errorMessage
        };
    }
}
