using MediatR;

namespace CleanArchitecture.Application.Personas.Commands.ResetPersonaDevice;

public class ResetPersonaDeviceCommand : IRequest<ResetPersonaDeviceResult>
{
    public Guid PersonaId { get; set; }
}
