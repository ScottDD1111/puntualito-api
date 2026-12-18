namespace CleanArchitecture.Application.Personas.Commands.ResetPersonaPassword;

public class ResetPersonaPasswordResult
{
    public bool IsSuccess { get; set; }
    public string? ErrorMessage { get; set; }
    public Guid PersonaId { get; set; }
    public string? TempPassword { get; set; }  // Only returned if password was auto-generated

    public static ResetPersonaPasswordResult Success(Guid personaId, string? tempPassword = null) => new()
    {
        IsSuccess = true,
        PersonaId = personaId,
        TempPassword = tempPassword
    };

    public static ResetPersonaPasswordResult Failure(string errorMessage) => new()
    {
        IsSuccess = false,
        ErrorMessage = errorMessage
    };
}
