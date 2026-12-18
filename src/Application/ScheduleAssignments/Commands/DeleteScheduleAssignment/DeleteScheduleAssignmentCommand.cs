using MediatR;

namespace CleanArchitecture.Application.ScheduleAssignments.Commands.DeleteScheduleAssignment;

public class DeleteScheduleAssignmentCommand : IRequest<DeleteScheduleAssignmentResult>
{
    public Guid ScheduleAssignmentId { get; set; }
}

public class DeleteScheduleAssignmentResult
{
    public bool IsSuccess { get; }
    public string ErrorMessage { get; }

    private DeleteScheduleAssignmentResult(bool isSuccess, string errorMessage)
    {
        IsSuccess = isSuccess;
        ErrorMessage = errorMessage;
    }

    public static DeleteScheduleAssignmentResult Success()
    {
        return new DeleteScheduleAssignmentResult(true, string.Empty);
    }

    public static DeleteScheduleAssignmentResult Failure(string errorMessage)
    {
        return new DeleteScheduleAssignmentResult(false, errorMessage);
    }
}
