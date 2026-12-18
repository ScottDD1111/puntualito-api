using CleanArchitecture.Domain.Enums;
using MediatR;

namespace CleanArchitecture.Application.HourlyRates.Commands.CreateHourlyRate;

public class CreateHourlyRateCommand : IRequest<HourlyRateResult>
{
    public Guid? TenantId { get; set; }
    public Guid? GroupId { get; set; }
    public Guid? EmployeeCategoryId { get; set; }
    public Guid? PersonaId { get; set; }
    public RateType RateType { get; set; } = RateType.Regular;
    public decimal RatePerHour { get; set; }
    public string Currency { get; set; } = "ARS";
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public int? OvertimeAfterMinutes { get; set; }
    public decimal? OvertimeMultiplier { get; set; }
    public string? Description { get; set; }
}
