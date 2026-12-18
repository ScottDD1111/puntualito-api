using MediatR;

namespace CleanArchitecture.Application.HourlyRates.Commands.DeleteHourlyRate;

public class DeleteHourlyRateCommand : IRequest<HourlyRateResult>
{
    public Guid HourlyRateId { get; set; }
}
