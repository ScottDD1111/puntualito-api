using CleanArchitecture.Domain.Entities;
using FluentValidation;

namespace CleanArchitecture.Application.Tenants.Commands.UpdateGeolocationSettings;

public class UpdateTenantGeolocationSettingsCommandValidator : AbstractValidator<UpdateTenantGeolocationSettingsCommand>
{
    public UpdateTenantGeolocationSettingsCommandValidator()
    {
        RuleFor(x => x.TenantId)
            .NotEmpty()
            .WithMessage("TenantId es requerido");

        RuleFor(x => x.DefaultRadiusMeters)
            .InclusiveBetween(
                TenantGeolocationSettings.SystemMinAllowedRadius,
                TenantGeolocationSettings.SystemMaxAllowedRadius)
            .WithMessage($"El radio por defecto debe estar entre {TenantGeolocationSettings.SystemMinAllowedRadius} y {TenantGeolocationSettings.SystemMaxAllowedRadius} metros");

        RuleFor(x => x.ValidationMode)
            .IsInEnum()
            .WithMessage("Modo de validación inválido. Use: Disabled, Permissive o Strict");
    }
}
