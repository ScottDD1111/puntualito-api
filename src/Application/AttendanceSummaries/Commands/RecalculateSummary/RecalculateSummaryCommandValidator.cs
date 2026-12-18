using FluentValidation;

namespace CleanArchitecture.Application.AttendanceSummaries.Commands.RecalculateSummary;

public class RecalculateSummaryCommandValidator : AbstractValidator<RecalculateSummaryCommand>
{
    public RecalculateSummaryCommandValidator()
    {
        RuleFor(x => x.PersonaId)
            .NotEmpty()
            .WithMessage("El ID de la persona es requerido");

        When(x => x.Date.HasValue, () =>
        {
            RuleFor(x => x.Date)
                .Must(date => date <= DateOnly.FromDateTime(DateTime.Today))
                .WithMessage("La fecha no puede ser futura");

            RuleFor(x => x.Date)
                .Must(date => date >= DateOnly.FromDateTime(DateTime.Today.AddYears(-1)))
                .WithMessage("La fecha no puede ser anterior a un año");
        });
    }
}
