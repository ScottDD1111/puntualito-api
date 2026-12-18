using MediatR;

namespace CleanArchitecture.Application.AttendanceSummaries.Commands.RecalculateSummary;

public class RecalculateSummaryCommand : IRequest<RecalculateSummaryResult>
{
    public Guid PersonaId { get; set; }
    public DateOnly? Date { get; set; }
}
