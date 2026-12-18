using MediatR;

namespace CleanArchitecture.Application.Attendances.Commands.ApproveOvertime;

public record ApproveOvertimeCommand : IRequest<ApproveOvertimeResult>
{
    public Guid SummaryId { get; init; }
    public string? Notes { get; init; }
    public int? ApprovedMinutes { get; set; }  // Supervisor can adjust minutes
}

public record RejectOvertimeCommand : IRequest<ApproveOvertimeResult>
{
    public Guid SummaryId { get; init; }
    public string? Reason { get; init; }
}

public record ApproveOvertimeResult
{
    public bool IsSuccess { get; init; }
    public string? Message { get; init; }
    public Guid? SummaryId { get; init; }

    public static ApproveOvertimeResult Success(Guid summaryId) => new()
    {
        IsSuccess = true,
        SummaryId = summaryId,
        Message = "Overtime procesado exitosamente"
    };

    public static ApproveOvertimeResult Failure(string message) => new()
    {
        IsSuccess = false,
        Message = message
    };
}
