using FluentValidation;

namespace CleanArchitecture.Application.GroupLocations.Commands.UpdateGroupLocation;

public class UpdateGroupLocationCommandValidator : AbstractValidator<UpdateGroupLocationCommand>
{
    public UpdateGroupLocationCommandValidator()
    {
        RuleFor(x => x.LocationId)
            .NotEmpty().WithMessage("El LocationId es requerido");

        RuleFor(x => x.GroupId)
            .NotEmpty().WithMessage("El GroupId es requerido");

        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("El nombre es requerido")
            .MaximumLength(100).WithMessage("El nombre no puede exceder 100 caracteres");

        RuleFor(x => x.Description)
            .MaximumLength(500).WithMessage("La descripción no puede exceder 500 caracteres");

        RuleFor(x => x.Latitude)
            .InclusiveBetween(-90, 90).WithMessage("La latitud debe estar entre -90 y 90");

        RuleFor(x => x.Longitude)
            .InclusiveBetween(-180, 180).WithMessage("La longitud debe estar entre -180 y 180");

        RuleFor(x => x.RadiusMeters)
            .GreaterThan(0).WithMessage("El radio debe ser mayor a 0")
            .LessThanOrEqualTo(10000).WithMessage("El radio no puede exceder 10,000 metros");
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

    }
}
