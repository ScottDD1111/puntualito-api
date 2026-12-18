using FluentValidation;
using CleanArchitecture.Domain.Helpers;

namespace CleanArchitecture.Application.Features.Tenants.Commands.UpdateTenant;

public class UpdateTenantCommandValidator : AbstractValidator<UpdateTenantCommand>
{
    public UpdateTenantCommandValidator()
    {
        RuleFor(x => x.TenantId)
            .NotEmpty();

        RuleFor(x => x.Data.Name)
            .NotEmpty()
            .MaximumLength(200);

        // ESTA PUERTA NO VALIDABA LA ZONA. Solo NotEmpty y MaximumLength(50), asi que un PUT
        // con Timezone="basura" entraba, y el Create si la validaba desde el principio: la
        // misma regla aplicada a una sola de las dos puertas. Alcanzaba con editar la empresa
        // una vez para dejarla con una zona que no resuelve.
        //
        // Mismo criterio que el Create y que el validador de dispositivos, del helper del
        // dominio.
        RuleFor(x => x.Data.Timezone)
            .NotEmpty().WithMessage("Zona horaria es requerida")
            .MaximumLength(50)
            .Must(HoraLocalDelTenant.EsZonaReconocida)
            .WithMessage("Zona horaria invalida: tiene que ser un identificador reconocido, "
                       + "como 'America/Argentina/Buenos_Aires' o 'Europe/Madrid'");

        RuleFor(x => x.Data.MaxUsers)
            .GreaterThan(0);

        RuleFor(x => x.Data.MaxPersons)
            .GreaterThan(0);
    }
}
