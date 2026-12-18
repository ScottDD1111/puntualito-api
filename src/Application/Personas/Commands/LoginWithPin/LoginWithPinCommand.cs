using CleanArchitecture.Application.Common.Seguridad;
using System.Security.Cryptography;
using System.Text;
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Personas.Commands.LoginPersona;
using CleanArchitecture.Application.Personas.Dtos;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Application.Personas.Commands.LoginWithPin;

/// <summary>
/// Volver a entrar con el PIN, sin email ni contrasena. ANONIMO.
///
/// Spec: specs/puesta-en-marcha/design.md (carpeta padre). Task 030.
///
/// POR QUE EXISTE: el JWT dura 60 minutos y no hay refresh (el endpoint /personas/refresh
/// ni siquiera existe). Sin esto, quien se activo con un codigo queda afuera para siempre
/// una hora despues: no tiene mail ni contrasena con que volver a autenticarse. Era el
/// agujero que dejaba la activacion a mitad de camino.
/// </summary>
public record LoginWithPinCommand : IRequest<PersonaLoginResultDto>
{
    public string? Documento { get; init; }

    /// <summary>Ya viene hasheado desde el movil: hash(pin + deviceId).</summary>
    public string? PinCode { get; init; }

    public string? PhysicalDeviceId { get; init; }
}

public class LoginWithPinCommandHandler : IRequestHandler<LoginWithPinCommand, PersonaLoginResultDto>
{
    /// <summary>
    /// Un PIN de 6 digitos son un millon de combinaciones: scripteables desde el celular
    /// robado. El vinculo con el dispositivo ya filtra muchisimo, pero no alcanza solo.
    /// </summary>
    public const int IntentosAntesDeBloquear = 8;

    /// <summary>
    /// Bloqueo TEMPORAL, no permanente. Dejar a alguien afuera para siempre por tipear mal
    /// su propio PIN convierte un olvido en un llamado al dueno y una visita nuestra.
    /// </summary>
    public static readonly TimeSpan DuracionDelBloqueo = TimeSpan.FromMinutes(15);

    /// <summary>
    /// A proposito NO dice que fallo. Distinguir "ese documento no existe" de "el PIN esta
    /// mal" le confirma a quien prueba que tiene medio par valido.
    /// </summary>
    private const string MensajeGenerico = "El documento o el PIN no son correctos.";

    private readonly IApplicationDbContext _context;
    private readonly IAppLogger _logger;
    private readonly ISender _sender;

    public LoginWithPinCommandHandler(IApplicationDbContext context, IAppLogger logger, ISender sender)
    {
        _context = context;
        _logger = logger;
        _sender = sender;
    }

    public async Task<PersonaLoginResultDto> Handle(LoginWithPinCommand request, CancellationToken cancellationToken)
    {
        var documento = (request.Documento ?? string.Empty).Trim();
        var pin = (request.PinCode ?? string.Empty).Trim();
        var dispositivo = (request.PhysicalDeviceId ?? string.Empty).Trim();

        if (documento.Length == 0 || pin.Length == 0 || dispositivo.Length == 0)
        {
            return Rechazo(MensajeGenerico);
        }

        // El vinculo con el DISPOSITIVO es la defensa principal: el PIN esta hasheado
        // contra el id del celular, asi que el mismo PIN desde otro telefono no coincide.
        // Pedirlo explicitamente ademas evita barrer documentos desde cualquier lado.
        var persona = await _context.Personas
            .FirstOrDefaultAsync(p => p.DocumentNumber == documento
                                      && p.DeviceAssignedId == dispositivo
                                      && p.IsActive,
                                 cancellationToken);

        if (persona is null || persona.EnrollmentStatus != EnrollmentStatus.Enrolled
            || string.IsNullOrEmpty(persona.PinCode))
        {
            _logger.LogWarning("Login por PIN rechazado: no hay persona enrolada para ese documento y dispositivo",
                typeof(LoginWithPinCommandHandler));
            return Rechazo(MensajeGenerico);
        }

        var ahora = DateTime.UtcNow;
        var intentos = await ObtenerOCrearRegistroDeIntentosAsync(persona, cancellationToken);

        if (intentos.LockedUntil is DateTime bloqueadoHasta && bloqueadoHasta > ahora)
        {
            var minutos = Math.Max(1, (int)Math.Ceiling((bloqueadoHasta - ahora).TotalMinutes));

            _logger.LogWarning("Login por PIN bloqueado para la persona {PersonaId} hasta {Hasta}",
                typeof(LoginWithPinCommandHandler), persona.PersonaId, bloqueadoHasta);

            // Aca si se es especifico: quien esta bloqueado es el duenio del telefono, y
            // decirle "esperá 10 minutos" es la unica forma de que no siga intentando.
            return Rechazo($"Demasiados intentos. Probá de nuevo en {minutos} minutos.");
        }

        if (HashDePin.EsFormatoViejo(persona.PinCode))
        {
            // Guardado antes de que el servidor hasheara: no se acepta, porque seria aceptar
            // un valor que se puede copiar de la base y replicar. Se recupera reactivandose.
            _logger.LogWarning(
                "Persona {PersonaId} tiene el PIN en el formato viejo sin hash del servidor; tiene que volver a activarse",
                typeof(LoginWithPinCommandHandler), persona.PersonaId);
        }

        if (!HashDePin.Verificar(persona.PinCode, pin))
        {
            intentos.FailedAttempts++;
            intentos.LastUsed = ahora;

            if (intentos.FailedAttempts >= IntentosAntesDeBloquear)
            {
                intentos.LockedUntil = ahora.Add(DuracionDelBloqueo);
                intentos.FailedAttempts = 0;
            }

            await _context.SaveChangesAsync(cancellationToken);
            return Rechazo(MensajeGenerico);
        }

        // PIN correcto: se limpia el contador. Si no, ocho errores acumulados a lo largo de
        // meses terminarian bloqueando a alguien que siempre entro bien.
        intentos.FailedAttempts = 0;
        intentos.LockedUntil = null;
        intentos.LastUsed = ahora;
        persona.LastLoginAt = ahora;

        await _context.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Login por PIN exitoso para la persona {PersonaId}",
            typeof(LoginWithPinCommandHandler), persona.PersonaId);

        // La sesion la arma el MISMO codigo que el login. Duplicarla haria que el movil vea
        // cosas distintas segun como entro.
        return await _sender.Send(new LoginPersonaCommand
        {
            PersonaYaVerificada = persona.PersonaId,
            PhysicalDeviceId = dispositivo,
        }, cancellationToken);
    }

    /// <summary>
    /// El contador vive en PersonAuthMethod, que ya existia con los campos justos
    /// (AuthData "Hash de PIN", FailedAttempts, LockedUntil) y nunca se habia usado. Se crea
    /// la fila la primera vez, asi no hace falta migrar nada ni tocar el alta.
    /// </summary>
    private async Task<PersonAuthMethod> ObtenerOCrearRegistroDeIntentosAsync(
        Domain.Entities.Persona persona,
        CancellationToken cancellationToken)
    {
        var registro = await _context.PersonAuthMethods
            .FirstOrDefaultAsync(m => m.PersonaId == persona.PersonaId
                                      && m.AuthMethod == AuthenticationMethod.Code,
                                 cancellationToken);

        if (registro is not null)
        {
            return registro;
        }

        registro = new PersonAuthMethod
        {
            Id = Guid.NewGuid(),
            TenantId = persona.TenantId ?? Guid.Empty,
            PersonaId = persona.PersonaId,
            AuthMethod = AuthenticationMethod.Code,
            IsEnabled = true,
            IsPrimary = true,
            FailedAttempts = 0,
        };

        _context.PersonAuthMethods.Add(registro);
        return registro;
    }

    private static PersonaLoginResultDto Rechazo(string mensaje)
        => new() { Success = false, ErrorMessage = mensaje };
}
