using FluentValidation;

namespace CleanArchitecture.Application.AttendanceSummaries.Commands.GenerateDailySummaries;

public class GenerateDailySummariesCommandValidator : AbstractValidator<GenerateDailySummariesCommand>
{
    public GenerateDailySummariesCommandValidator()
    {
        When(x => x.TenantId.HasValue, () =>
        {
            RuleFor(x => x.TenantId)
                .NotEqual(Guid.Empty)
                .WithMessage("El TenantId no puede estar vacío");
        });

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
