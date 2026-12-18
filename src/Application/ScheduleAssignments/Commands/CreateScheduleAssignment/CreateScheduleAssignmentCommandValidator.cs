using FluentValidation;

namespace CleanArchitecture.Application.ScheduleAssignments.Commands.CreateScheduleAssignment;

public class CreateScheduleAssignmentCommandValidator : AbstractValidator<CreateScheduleAssignmentCommand>
{
    public CreateScheduleAssignmentCommandValidator()
    {
        RuleFor(x => x.ShiftTemplateId)
            .NotEmpty()
            .WithMessage("El ID de la plantilla de turno es requerido");

        RuleFor(x => x.DayOfWeek)
            .IsInEnum()
            .WithMessage("El día de la semana no es válido");

        RuleFor(x => x.Priority)
            .GreaterThan(0)
            .WithMessage("La prioridad debe ser mayor a 0")
            .LessThanOrEqualTo(1000)
            .WithMessage("La prioridad no puede exceder 1000");

        RuleFor(x => x)
            .Must(x => (x.GroupId.HasValue && !x.PersonaId.HasValue) || (!x.GroupId.HasValue && x.PersonaId.HasValue))
            .WithMessage("Debe especificar GroupId O PersonaId, pero no ambos ni ninguno")
            .WithName("GroupId/PersonaId");
    }
}
