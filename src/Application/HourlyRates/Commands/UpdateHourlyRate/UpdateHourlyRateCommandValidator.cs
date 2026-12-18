using FluentValidation;

namespace CleanArchitecture.Application.HourlyRates.Commands.UpdateHourlyRate;

public class UpdateHourlyRateCommandValidator : AbstractValidator<UpdateHourlyRateCommand>
{
    public UpdateHourlyRateCommandValidator()
    {
        RuleFor(x => x.HourlyRateId)
            .NotEmpty()
            .WithMessage("El ID de la tarifa es requerido");

        RuleFor(x => x.RatePerHour)
            .GreaterThan(0)
            .WithMessage("La tarifa por hora debe ser mayor a 0");

        RuleFor(x => x.Currency)
            .NotEmpty()
            .WithMessage("La moneda es requerida")
            .Length(3)
            .WithMessage("El código de moneda debe tener 3 caracteres (ISO 4217)");

        RuleFor(x => x.EffectiveFrom)
            .NotEmpty()
            .WithMessage("La fecha de vigencia es requerida");

        RuleFor(x => x.EffectiveTo)
            .GreaterThan(x => x.EffectiveFrom)
            .When(x => x.EffectiveTo.HasValue)
            .WithMessage("La fecha de fin debe ser posterior a la fecha de inicio");

        RuleFor(x => x.OvertimeAfterMinutes)
            .GreaterThan(0).When(x => x.OvertimeAfterMinutes.HasValue)
            .WithMessage("El umbral de horas extra debe ser mayor a 0 minutos");

        RuleFor(x => x.OvertimeMultiplier)
            .GreaterThan(1.0m).When(x => x.OvertimeMultiplier.HasValue)
            .WithMessage("El multiplicador de horas extra debe ser mayor a 1.0");

        RuleFor(x => x.OvertimeMultiplier)
            .LessThanOrEqualTo(10).When(x => x.OvertimeMultiplier.HasValue)
            .WithMessage("El multiplicador de horas extra no puede exceder 10");

        RuleFor(x => x.Description)
            .MaximumLength(500)
            .When(x => !string.IsNullOrEmpty(x.Description));
    }
}
