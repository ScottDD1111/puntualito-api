namespace CleanArchitecture.Application.Personas.Commands.ResetPersonaEnrollment;

public class ResetPersonaEnrollmentResult
{
    public bool IsSuccess { get; set; }
    public string Message { get; set; } = string.Empty;
    public Guid PersonaId { get; set; }

    public static ResetPersonaEnrollmentResult Success(Guid personaId) => new()
    {
        IsSuccess = true,
        Message = "Enrollment reseteado exitosamente. La persona debe completar el proceso de enrollment nuevamente.",
        PersonaId = personaId
    };

    public static ResetPersonaEnrollmentResult Failure(string message) => new()
    {
        IsSuccess = false,
        Message = message
    };
}
