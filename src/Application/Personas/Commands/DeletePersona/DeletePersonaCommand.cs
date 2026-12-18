using MediatR;

namespace CleanArchitecture.Application.Personas.Commands.DeletePersona;

public record DeletePersonaCommand : IRequest<DeletePersonaResult>
{
    public Guid PersonaId { get; init; }
    public bool HardDelete { get; init; } = false; // Default to soft delete
}
