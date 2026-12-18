using CleanArchitecture.Domain.Enums;

namespace CleanArchitecture.Application.ScheduleAssignments;

public class ScheduleAssignmentDto
{
    public Guid ScheduleAssignmentId { get; set; }
    public Guid TenantId { get; set; }
    public Guid ShiftTemplateId { get; set; }
    public string ShiftTemplateName { get; set; } = string.Empty;
    public string ShiftTemplateCode { get; set; } = string.Empty;
    public TimeOnly ShiftStartTime { get; set; }
    public TimeOnly ShiftEndTime { get; set; }
    public Guid? GroupId { get; set; }
    public string? GroupName { get; set; }
    public Guid? PersonId { get; set; }
    public string? PersonName { get; set; }
    public WorkDayOfWeek DayOfWeek { get; set; }
    public string DayOfWeekName { get; set; } = string.Empty;
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public int Priority { get; set; }
    public bool IsActive { get; set; }
    public DateTimeOffset Created { get; set; }
    public DateTimeOffset LastModified { get; set; }
}

public class ScheduleAssignmentResult
{
    public bool IsSuccess { get; }
    public string ErrorMessage { get; }
    public Guid? ScheduleAssignmentId { get; }
    public ScheduleAssignmentDto? Assignment { get; }

    private ScheduleAssignmentResult(bool isSuccess, string errorMessage, Guid? scheduleAssignmentId, ScheduleAssignmentDto? assignment)
    {
        IsSuccess = isSuccess;
        ErrorMessage = errorMessage;
        ScheduleAssignmentId = scheduleAssignmentId;
        Assignment = assignment;
    }

    public static ScheduleAssignmentResult Success(Guid scheduleAssignmentId, ScheduleAssignmentDto assignment)
    {
        return new ScheduleAssignmentResult(true, string.Empty, scheduleAssignmentId, assignment);
    }

    public static ScheduleAssignmentResult Failure(string errorMessage)
    {
        return new ScheduleAssignmentResult(false, errorMessage, null, null);
    }
}
