using CleanArchitecture.Domain.Entities;
using FluentValidation;

namespace CleanArchitecture.Application.Tenants.Commands.AplicarUbicacion;

/// <summary>
/// Los limites del radio son los del sistema, no elegidos acá: se copian de
/// UpdateTenantGeolocationSettingsCommandValidator para que las dos puertas que configuran area
/// no acepten cosas distintas.
/// </summary>
public class AplicarUbicacionCommandValidator : AbstractValidator<AplicarUbicacionCommand>
{
    public AplicarUbicacionCommandValidator()
    {
        RuleFor(x => x.TenantId)
            .NotEmpty().WithMessage("Falta la empresa");

        RuleFor(x => x.Latitude)
            .InclusiveBetween(-90, 90).WithMessage("La latitud tiene que estar entre -90 y 90");

        RuleFor(x => x.Longitude)
            .InclusiveBetween(-180, 180).WithMessage("La longitud tiene que estar entre -180 y 180");

        // (0,0) NO es una ubicacion: es el Golfo de Guinea, y en la practica significa "nadie
        // cargo las coordenadas". Las dos propiedades son decimal NO nullable, asi que cuando
        // no vienen en el body valen 0, y el InclusiveBetween de arriba las acepta porque 0
        // esta entre -90 y 90. Una ubicacion asi queda a unos 7.000.000 de metros de Argentina
        // y hace desbordar GeoDistanceMeters —decimal(8,2)— en TODAS las marcas de ese grupo.
        // En el /sync eso tira el lote completo y deja el celular reintentando para siempre.
        //
        // Se valida el objeto y no cada campo porque la condicion es de los dos juntos: una
        // longitud 0 sola es valida (pasa por Greenwich) y una latitud 0 sola tambien (Ecuador).
        RuleFor(x => x)
            .Must(x => !(x.Latitude == 0 && x.Longitude == 0))
            .WithName("Coordenadas")
            .WithMessage("Hay que indicar las coordenadas de la ubicacion: (0,0) no es un lugar valido");

        RuleFor(x => x.RadiusMeters)
            .InclusiveBetween(
                TenantGeolocationSettings.SystemMinAllowedRadius,
                TenantGeolocationSettings.SystemMaxAllowedRadius)
            .WithMessage(
                $"El radio tiene que estar entre {TenantGeolocationSettings.SystemMinAllowedRadius} " +
                $"y {TenantGeolocationSettings.SystemMaxAllowedRadius} metros");
    }
}
