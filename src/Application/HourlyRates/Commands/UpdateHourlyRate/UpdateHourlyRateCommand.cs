using CleanArchitecture.Domain.Enums;
using MediatR;

namespace CleanArchitecture.Application.HourlyRates.Commands.UpdateHourlyRate;

public class UpdateHourlyRateCommand : IRequest<HourlyRateResult>
{
    public Guid HourlyRateId { get; set; }
    public RateType RateType { get; set; }
    public decimal RatePerHour { get; set; }
    public string Currency { get; set; } = "ARS";
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public int? OvertimeAfterMinutes { get; set; }
    public decimal? OvertimeMultiplier { get; set; }
    public bool IsActive { get; set; }
    public string? Description { get; set; }
}
