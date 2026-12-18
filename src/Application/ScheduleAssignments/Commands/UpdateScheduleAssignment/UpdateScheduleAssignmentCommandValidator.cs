using FluentValidation;

namespace CleanArchitecture.Application.ScheduleAssignments.Commands.UpdateScheduleAssignment;

public class UpdateScheduleAssignmentCommandValidator : AbstractValidator<UpdateScheduleAssignmentCommand>
{
    public UpdateScheduleAssignmentCommandValidator()
    {
        RuleFor(x => x.ScheduleAssignmentId)
            .NotEmpty()
            .WithMessage("El ID de la asignación es requerido");

        When(x => x.ShiftTemplateId.HasValue, () =>
        {
            RuleFor(x => x.ShiftTemplateId)
                .NotEmpty()
                .WithMessage("El ID de la plantilla de turno no puede estar vacío");
        });

        When(x => x.DayOfWeek.HasValue, () =>
        {
            RuleFor(x => x.DayOfWeek)
                .IsInEnum()
                .WithMessage("El día de la semana no es válido");
        });

        When(x => x.Priority.HasValue, () =>
        {
            RuleFor(x => x.Priority)
                .GreaterThan(0)
                .WithMessage("La prioridad debe ser mayor a 0")
                .LessThanOrEqualTo(1000)
                .WithMessage("La prioridad no puede exceder 1000");
        });
    }
}
