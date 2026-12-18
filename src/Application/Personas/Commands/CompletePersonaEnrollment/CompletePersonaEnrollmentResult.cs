namespace CleanArchitecture.Application.Personas.Commands.CompletePersonaEnrollment;

public class CompletePersonaEnrollmentResult
{
    public bool Succeeded { get; set; }
    public string Message { get; set; } = string.Empty;
    public Guid PersonaId { get; set; }
    public DateTime? EnrolledAt { get; set; }

    public static CompletePersonaEnrollmentResult Success(Guid personaId, DateTime enrolledAt) => new()
    {
        Succeeded = true,
        Message = "Enrollment completado exitosamente",
        PersonaId = personaId,
        EnrolledAt = enrolledAt
    };

    public static CompletePersonaEnrollmentResult Failure(string message) => new()
    {
        Succeeded = false,
        Message = message
    };
}
