using FluentValidation;

namespace CleanArchitecture.Application.ShiftTemplates.Commands.UpdateShiftTemplate;

public class UpdateShiftTemplateCommandValidator : AbstractValidator<UpdateShiftTemplateCommand>
{
    public UpdateShiftTemplateCommandValidator()
    {
        RuleFor(x => x.ShiftTemplateId)
            .NotEmpty()
            .WithMessage("El ID de la plantilla de turno es requerido");

        RuleFor(x => x.Name)
            .NotEmpty()
            .WithMessage("El nombre de la plantilla de turno es requerido")
            .MaximumLength(200)
            .WithMessage("El nombre no puede exceder 200 caracteres");

        RuleFor(x => x.Code)
            .NotEmpty()
            .WithMessage("El código de la plantilla es requerido")
            .MaximumLength(50)
            .WithMessage("El código no puede exceder 50 caracteres")
            .Matches(@"^[A-Za-z0-9_-]+$")
            .WithMessage("El código solo puede contener letras, números, guiones y guiones bajos");

        RuleFor(x => x.ExitToleranceMinutes)
            .GreaterThanOrEqualTo(0)
            .WithMessage("Los minutos de gracia para tardanza no pueden ser negativos")
            .LessThanOrEqualTo(120)
            .WithMessage("Los minutos de gracia para tardanza no pueden exceder 120 minutos");

        RuleFor(x => x.EntryToleranceMinutes)
            .GreaterThanOrEqualTo(0)
            .WithMessage("Los minutos de gracia para entrada anticipada no pueden ser negativos")
            .LessThanOrEqualTo(120)
            .WithMessage("Los minutos de gracia para entrada anticipada no pueden exceder 120 minutos");

        RuleFor(x => x.BreakMinutes)
            .GreaterThanOrEqualTo(0)
            .WithMessage("Los minutos de descanso no pueden ser negativos")
            .LessThanOrEqualTo(180)
            .WithMessage("Los minutos de descanso no pueden exceder 180 minutos");

        RuleFor(x => x.MinHoursRequired)
            .GreaterThan(0)
            .WithMessage("Las horas mínimas requeridas deben ser mayores a 0")
            .LessThanOrEqualTo(24)
            .WithMessage("Las horas mínimas requeridas no pueden exceder 24 horas")
            .When(x => x.MinHoursRequired.HasValue);

        RuleFor(x => x.RateMultiplier)
            .GreaterThan(0)
            .WithMessage("El multiplicador de tarifa debe ser mayor a 0")
            .LessThanOrEqualTo(10)
            .WithMessage("El multiplicador de tarifa no puede exceder 10");

        RuleFor(x => x.Color)
            .MaximumLength(20)
            .WithMessage("El color no puede exceder 20 caracteres")
            .When(x => !string.IsNullOrEmpty(x.Color));

        RuleFor(x => x.Description)
            .MaximumLength(500)
            .WithMessage("La descripción no puede exceder 500 caracteres")
            .When(x => !string.IsNullOrEmpty(x.Description));
    }
}
