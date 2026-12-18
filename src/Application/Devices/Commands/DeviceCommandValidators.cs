using CleanArchitecture.Application.Devices.Commands;
using FluentValidation;
using CleanArchitecture.Domain.Helpers;

namespace CleanArchitecture.Application.Devices.Commands;

/// <summary>
/// Lo que se valida al registrar un reloj biometrico.
///
/// POR QUE ESTE ARCHIVO EXISTE: no habia NINGUN validador de Devices. Hay veinte validadores en
/// Application y ninguno era de dispositivos, asi que Timezone, nombre y plataforma entraban
/// crudos desde el request.
///
/// Y la zona NO es un campo cosmetico en este caso: el reloj manda hora de PARED sin offset, asi
/// que esa zona es lo unico que permite saber a que instante corresponde cada fichaje. Con una
/// zona mal escrita, el procesador cae al respaldo y TODAS las marcas de ese reloj entran
/// corridas por el offset del lugar, con Status=Synced, sin un solo error visible. Arreglar la
/// zona despues no recupera las marcas ya guardadas.
///
/// Compará con el tenant, que si validaba su zona desde el principio
/// (CreateTenantCommandValidator). Era la misma regla aplicada a una sola de las dos puertas.
/// </summary>
public class CreateDeviceCommandValidator : AbstractValidator<CreateDeviceCommand>
{
    public CreateDeviceCommandValidator()
    {
        RuleFor(x => x.PhysicalDeviceId)
            .NotEmpty().WithMessage("El numero de serie del dispositivo es requerido")
            .MaximumLength(100).WithMessage("El numero de serie no puede exceder 100 caracteres");

        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("El nombre del dispositivo es requerido")
            .MaximumLength(200).WithMessage("El nombre no puede exceder 200 caracteres");

        RuleFor(x => x.Timezone)
            .Must(ZonaHorariaDeLasDeVerdad)
            .WithMessage("Zona horaria invalida: tiene que ser un identificador IANA reconocido, "
                       + "como 'America/Argentina/Buenos_Aires' o 'Europe/Madrid'");
    }

    /// <summary>
    /// Vacia se acepta (el procesador cae a la zona de la empresa), pero si viene algo tiene que
    /// resolver DE VERDAD.
    ///
    /// OJO: a proposito NO se copia el BeValidTimezone del validador de tenants, que ante un
    /// fallo del lookup acepta cualquier cosa que EMPIECE con "America/", "Europe/" o "Asia/".
    /// Con ese criterio "America/Nonexistent" pasa, y es justo el typo que se quiere atajar.
    /// </summary>
    public static bool ZonaHorariaDeLasDeVerdad(string? zona)
    {
        if (string.IsNullOrWhiteSpace(zona)) return true;

        // Por el helper del dominio, que es el mismo criterio que usan los validadores de
        // tenant y los cinco caminos de marcaje. Al escribir este archivo puse aca mi propia
        // llamada a TryFindSystemTimeZoneById, o sea que cree una segunda definicion de "zona
        // valida" mientras arreglaba justamente ese problema en otro lado.
        return HoraLocalDelTenant.EsZonaReconocida(zona);
    }
}

/// <summary>
/// Mismo criterio al editar. Iba aparte porque el Update tiene su propio comando, y sin esto la
/// puerta de atras quedaba abierta: se creaba el dispositivo con una zona valida y se la pisaba
/// con basura en el primer PUT.
/// </summary>
public class UpdateDeviceCommandValidator : AbstractValidator<UpdateDeviceCommand>
{
    public UpdateDeviceCommandValidator()
    {
        RuleFor(x => x.Name)
            .MaximumLength(200).WithMessage("El nombre no puede exceder 200 caracteres");

        RuleFor(x => x.Timezone)
            .Must(CreateDeviceCommandValidator.ZonaHorariaDeLasDeVerdad)
            .WithMessage("Zona horaria invalida: tiene que ser un identificador IANA reconocido, "
                       + "como 'America/Argentina/Buenos_Aires' o 'Europe/Madrid'");
    }
}
