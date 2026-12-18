using CleanArchitecture.Domain.Enums;
using MediatR;

namespace CleanArchitecture.Application.ScheduleAssignments.Commands.CreateScheduleAssignment;

public class CreateScheduleAssignmentCommand : IRequest<ScheduleAssignmentResult>
{
    public Guid? TenantId { get; set; }
    public Guid ShiftTemplateId { get; set; }
    public Guid? GroupId { get; set; }
    public Guid? PersonaId { get; set; }
    public WorkDayOfWeek DayOfWeek { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public int Priority { get; set; } = 100;
}
