using MediatR;

namespace CleanArchitecture.Application.ShiftTemplates.Commands.UpdateShiftTemplate;

public class UpdateShiftTemplateCommand : IRequest<ShiftTemplateResult>
{
    public Guid ShiftTemplateId { get; set; }
    public required string Name { get; set; }
    public required string Code { get; set; }
    public TimeOnly StartTime { get; set; }
    public TimeOnly EndTime { get; set; }
    public int ExitToleranceMinutes { get; set; }
    public int EntryToleranceMinutes { get; set; }
    public int BreakMinutes { get; set; }
    public bool IsFlexible { get; set; }
    public decimal? MinHoursRequired { get; set; }
    public decimal RateMultiplier { get; set; } = 1.0m;
    public bool IsActive { get; set; }
    public string? Color { get; set; }
    public string? Description { get; set; }
}
