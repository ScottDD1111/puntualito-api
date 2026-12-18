using CleanArchitecture.Application.Personas.Dtos;
using MediatR;

namespace CleanArchitecture.Application.Personas.Commands.LoginPersona;

public record LoginPersonaCommand : IRequest<PersonaLoginResultDto>
{
    public string Email { get; init; } = string.Empty;
    public string Password { get; init; } = string.Empty;
    public string? PhysicalDeviceId { get; init; }

    /// <summary>
    /// SOLO para el flujo de activacion, dentro del proceso. La persona ya fue identificada
    /// con su codigo + documento, asi que no hay contrasena que verificar: se arma la sesion
    /// para ese PersonaId directamente.
    ///
    /// POR QUE ES SEGURO: el endpoint de login construye el comando campo por campo desde
    /// LoginPersonaRequest (Personas.cs), que NO tiene esta propiedad. No hay forma de
    /// setearla desde HTTP. Hay un test que lo verifica para que nadie la agregue sin darse
    /// cuenta de lo que implica.
    ///
    /// Existe para que la activacion devuelva EXACTAMENTE la misma sesion que el login, sin
    /// duplicar las 175 lineas que la arman. Dos copias de eso se separan y despues el movil
    /// ve cosas distintas segun como entro.
    /// </summary>
    internal Guid? PersonaYaVerificada { get; init; }
}
