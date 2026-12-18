using CleanArchitecture.Application.Common.Seguridad;
using CleanArchitecture.Application.Common.Dispositivos;
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Personas.Commands.LoginPersona;
using CleanArchitecture.Application.Personas.Dtos;
using CleanArchitecture.Domain.Enums;
using CleanArchitecture.Domain.Helpers;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Application.Personas.Commands.ActivatePersona;

/// <summary>
/// Activa a una persona con su codigo + documento y le deja el PIN elegido. ANONIMO.
///
/// Spec: specs/puesta-en-marcha/design.md, secciones 4 y 5.
///
/// Es el unico endpoint anonimo de la feature, y existe para romper un circulo cerrado:
/// para poner el PIN habia que estar logueado (complete-enrollment exige auth), y para
/// loguearse hacia falta email (Persona.CanLogin lo exige). El que no tiene mail no podia
/// ni empezar — y el producto es justamente para gente que ficha desde el celular.
/// </summary>
public record ActivatePersonaCommand : IRequest<PersonaLoginResultDto>
{
    public string? Codigo { get; init; }
    public string? Documento { get; init; }

    /// <summary>Ya viene hasheado desde el movil: hash(pin + deviceId).</summary>
    public string? PinCode { get; init; }

    public string? PhysicalDeviceId { get; init; }
}

public class ActivatePersonaCommandHandler : IRequestHandler<ActivatePersonaCommand, PersonaLoginResultDto>
{
    /// <summary>
    /// Intentos fallidos antes de quemar el codigo. Es un endpoint anonimo que recibe
    /// codigo + documento: sin freno, se puede barrer.
    /// </summary>
    public const int IntentosAntesDeQuemar = 10;

    /// <summary>
    /// A proposito NO dice cual de los dos estaba mal. Decir "el codigo existe pero el
    /// documento no coincide" le confirma a quien prueba que tiene medio par valido.
    /// </summary>
    private const string MensajeGenerico = "El codigo o el documento no son correctos.";

    private readonly IApplicationDbContext _context;
    private readonly IAppLogger _logger;
    private readonly ISender _sender;

    public ActivatePersonaCommandHandler(IApplicationDbContext context, IAppLogger logger, ISender sender)
    {
        _context = context;
        _logger = logger;
        _sender = sender;
    }

    public async Task<PersonaLoginResultDto> Handle(ActivatePersonaCommand request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.PinCode))
        {
            return Rechazo("El PIN es requerido.");
        }

        var codigo = GeneradorDeCodigos.Normalizar(request.Codigo);
        var documento = (request.Documento ?? string.Empty).Trim();

        if (codigo.Length == 0 || documento.Length == 0)
        {
            return Rechazo(MensajeGenerico);
        }

        var activacion = await _context.ActivationCodes
            .Include(c => c.Persona)
            .FirstOrDefaultAsync(c => c.Code == codigo, cancellationToken);

        if (activacion is null)
        {
            _logger.LogWarning("Activacion rechazada: codigo inexistente",
                typeof(ActivatePersonaCommandHandler));
            return Rechazo(MensajeGenerico);
        }

        var ahora = DateTime.UtcNow;

        if (!activacion.EstaVigente(ahora))
        {
            _logger.LogWarning("Activacion rechazada: codigo {Estado} para la persona {PersonaId}",
                typeof(ActivatePersonaCommandHandler), activacion.Estado(ahora), activacion.PersonaId);

            // Acá sí se puede ser específico: quien tiene el código es su dueño, y "vencido"
            // le dice qué pedir. No revela nada que no sepa ya.
            return Rechazo(activacion.Estado(ahora) switch
            {
                "Usado" => "Ese codigo ya fue usado. Pedi uno nuevo a tu empresa.",
                "Vencido" => "Ese codigo vencio. Pedi uno nuevo a tu empresa.",
                _ => "Ese codigo ya no sirve. Pedi uno nuevo a tu empresa.",
            });
        }

        var persona = activacion.Persona;

        if (persona is null || !persona.IsActive
            || !string.Equals(persona.DocumentNumber?.Trim(), documento, StringComparison.OrdinalIgnoreCase))
        {
            activacion.FailedAttempts++;

            if (activacion.FailedAttempts >= IntentosAntesDeQuemar)
            {
                activacion.Invalidated = true;
                _logger.LogWarning("Codigo de activacion quemado por {Intentos} intentos fallidos (persona {PersonaId})",
                    typeof(ActivatePersonaCommandHandler), activacion.FailedAttempts, activacion.PersonaId);
            }

            await _context.SaveChangesAsync(cancellationToken);
            return Rechazo(MensajeGenerico);
        }

        if (!persona.HasMobileAccess)
        {
            return Rechazo("Tu empresa no habilito el acceso desde el celular para vos.");
        }

        // --- activacion propiamente dicha ---
        persona.EnrollmentStatus = EnrollmentStatus.Enrolled;
        // SELF, no "ACTIVATION_CODE".
        //
        // Activarse con un codigo ES enrolarse uno mismo: la persona lo hizo sola, en su
        // propio celular. Y ademas el movil lo exige: SelfServiceValidator trata CUALQUIER
        // valor distinto de SELF como "te enrolo un supervisor" y bloquea el fichaje con
        // "Usa el modo asistido". Con "ACTIVATION_CODE" la persona activaba bien y despues
        // no podia marcar nunca.
        //
        // No se pierde trazabilidad: que se activo con un codigo queda en ActivationCode.UsedAt.
        persona.EnrollmentMethod = "SELF";
        // El movil manda sha256(pin + deviceId), pero el servidor NO guarda eso tal cual:
        // le aplica su propio hash con sal. Si guardara el valor del cliente, ese valor seria
        // la credencial y alcanzaria con leer la base para loguearse.
        // Ver Application/Common/Seguridad/HashDePin.cs.
        persona.PinCode = HashDePin.Proteger(request.PinCode);
        persona.EnrolledAt = ahora;
        persona.HasCredentials = true;
        persona.LastModified = DateTimeOffset.UtcNow;
        persona.LastModifiedBy = "ACTIVACION";

        // Vincular el celular.
        //
        // Son tres indices unicos los que cubren ese vinculo, no uno, y cualquiera de los tres
        // tira 2601 y se lleva puesta la activacion entera. El detalle de cada uno y del criterio
        // de reasignacion esta en VinculoDeDispositivo, compartido con complete-enrollment para
        // que los dos caminos no se separen.
        if (!string.IsNullOrWhiteSpace(request.PhysicalDeviceId))
        {
            await VinculoDeDispositivo.VincularAsync(
                _context,
                _logger,
                persona,
                request.PhysicalDeviceId,
                "ACTIVACION",
                ahora,
                cancellationToken,
                origen: typeof(ActivatePersonaCommandHandler));
        }

        activacion.UsedAt = ahora;

        await _context.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Persona {PersonaId} activada con codigo",
            typeof(ActivatePersonaCommandHandler), persona.PersonaId);

        // La sesion la arma el MISMO codigo que el login, con la persona ya verificada. Si
        // se duplicara, el movil veria cosas distintas segun como entro.
        return await _sender.Send(new LoginPersonaCommand
        {
            PersonaYaVerificada = persona.PersonaId,
            PhysicalDeviceId = request.PhysicalDeviceId,
        }, cancellationToken);
    }

    private static PersonaLoginResultDto Rechazo(string mensaje)
        => new() { Success = false, ErrorMessage = mensaje };
}
