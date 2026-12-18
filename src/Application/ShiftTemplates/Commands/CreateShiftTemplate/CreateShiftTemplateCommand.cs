using MediatR;

namespace CleanArchitecture.Application.ShiftTemplates.Commands.CreateShiftTemplate;

public class CreateShiftTemplateCommand : IRequest<ShiftTemplateResult>
{
    public Guid? TenantId { get; set; }
    public required string Name { get; set; }
    public required string Code { get; set; }
    public TimeOnly StartTime { get; set; }
    public TimeOnly EndTime { get; set; }
    public int ExitToleranceMinutes { get; set; } = 10;
    public int EntryToleranceMinutes { get; set; } = 30;
    public int BreakMinutes { get; set; } = 0;
    public bool IsFlexible { get; set; } = false;
    public decimal? MinHoursRequired { get; set; }
    public decimal RateMultiplier { get; set; } = 1.0m;
    public string? Color { get; set; }
    public string? Description { get; set; }
}
