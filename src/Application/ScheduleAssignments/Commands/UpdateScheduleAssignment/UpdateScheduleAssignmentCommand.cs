using CleanArchitecture.Domain.Enums;
using MediatR;

namespace CleanArchitecture.Application.ScheduleAssignments.Commands.UpdateScheduleAssignment;

public class UpdateScheduleAssignmentCommand : IRequest<ScheduleAssignmentResult>
{
    public Guid ScheduleAssignmentId { get; set; }
    public Guid? ShiftTemplateId { get; set; }
    public WorkDayOfWeek? DayOfWeek { get; set; }
    public DateOnly? EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public int? Priority { get; set; }
    public bool? IsActive { get; set; }
}
