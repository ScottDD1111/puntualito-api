using MediatR;

namespace CleanArchitecture.Application.AttendanceSummaries.Commands.GenerateDailySummaries;

public class GenerateDailySummariesCommand : IRequest<GenerateDailySummariesResult>
{
    public Guid? TenantId { get; set; }
    public DateOnly? Date { get; set; }
}
