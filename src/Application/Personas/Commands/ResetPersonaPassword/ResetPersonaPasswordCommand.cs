using MediatR;

namespace CleanArchitecture.Application.Personas.Commands.ResetPersonaPassword;

public class ResetPersonaPasswordCommand : IRequest<ResetPersonaPasswordResult>
{
    public Guid PersonaId { get; set; }
    public string? NewPassword { get; set; }  // If null, generate a temp password
    public bool RequirePasswordChange { get; set; } = true;
    public string? Reason { get; set; }
}
