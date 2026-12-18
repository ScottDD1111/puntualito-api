using CleanArchitecture.Application.Common.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Application.Personas.Commands.ResetPersonaDevice;

public class ResetPersonaDeviceCommandHandler : IRequestHandler<ResetPersonaDeviceCommand, ResetPersonaDeviceResult>
{
    private readonly IApplicationDbContext _context;
    private readonly IAppLogger _logger;
    private readonly IUser _currentUser;

    public ResetPersonaDeviceCommandHandler(
        IApplicationDbContext context,
        IAppLogger logger,
        IUser currentUser)
    {
        _context = context;
        _logger = logger;
        _currentUser = currentUser;
    }

    public async Task<ResetPersonaDeviceResult> Handle(ResetPersonaDeviceCommand request, CancellationToken cancellationToken)
    {
        var persona = await _context.Personas
            .FirstOrDefaultAsync(p => p.PersonaId == request.PersonaId, cancellationToken);

        if (persona == null)
        {
            return ResetPersonaDeviceResult.Failure("Persona no encontrada");
        }

        var previousDeviceId = persona.DeviceAssignedId;

        // 1. Si tiene dispositivo asignado, desvincularlo de la tabla Devices
        if (!string.IsNullOrEmpty(persona.DeviceAssignedId))
        {
            var device = await _context.Devices
                .FirstOrDefaultAsync(d => d.PhysicalDeviceId == persona.DeviceAssignedId, cancellationToken);

            if (device != null)
            {
                device.AssignedPersonaId = null;
                device.LastModifiedBy = _currentUser.PersonaId ?? "SYSTEM";
                device.LastModified = DateTime.UtcNow;
            }
        }

        // 2. Resetear campos de dispositivo en la persona
        persona.DeviceAssignedId = null;
        persona.ConfigurationSent = false;
        persona.LastModifiedBy = _currentUser.PersonaId ?? "SYSTEM";
        persona.LastModified = DateTimeOffset.UtcNow;

        await _context.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "Device reset for persona {PersonaId}. Previous device: {PreviousDeviceId}",
            typeof(ResetPersonaDeviceCommandHandler),
            request.PersonaId,
            previousDeviceId ?? "none");

        return ResetPersonaDeviceResult.Success(previousDeviceId);
    }
}
