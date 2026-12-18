using MediatR;

namespace CleanArchitecture.Application.Personas.Commands.CompletePersonaEnrollment;

public class CompletePersonaEnrollmentCommand : IRequest<CompletePersonaEnrollmentResult>
{
    public Guid PersonaId { get; set; }

    /// <summary>
    /// PIN hasheado (hash(pin + deviceId)) desde el cliente móvil
    /// </summary>
    public string? PinCode { get; set; }

    /// <summary>
    /// Método de enrollment: SELF, SUPERVISOR, ADMIN
    /// </summary>
    public string EnrollmentMethod { get; set; } = "SELF";

    /// <summary>
    /// Información del dispositivo (opcional, para logging)
    /// </summary>
    public DeviceInfoDto? DeviceInfo { get; set; }

    /// <summary>
    /// ID físico del dispositivo (para registro y validación)
    /// </summary>
    public string? PhysicalDeviceId { get; set; }
}

public class DeviceInfoDto
{
    public string? Platform { get; set; }
    public string? Version { get; set; }
}
