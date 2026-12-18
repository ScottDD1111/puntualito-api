using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Application.Personas.Commands.ResetPersonaEnrollment;

public class ResetPersonaEnrollmentCommandHandler : IRequestHandler<ResetPersonaEnrollmentCommand, ResetPersonaEnrollmentResult>
{
    private readonly IApplicationDbContext _context;
    private readonly IAppLogger _logger;
    private readonly IUser _currentUser;

    public ResetPersonaEnrollmentCommandHandler(
        IApplicationDbContext context,
        IAppLogger logger,
        IUser currentUser)
    {
        _context = context;
        _logger = logger;
        _currentUser = currentUser;
    }

    public async Task<ResetPersonaEnrollmentResult> Handle(ResetPersonaEnrollmentCommand request, CancellationToken cancellationToken)
    {
        var persona = await _context.Personas
            .FirstOrDefaultAsync(p => p.PersonaId == request.PersonaId, cancellationToken);

        if (persona == null)
        {
            return ResetPersonaEnrollmentResult.Failure("Persona no encontrada");
        }

        var previousStatus = persona.EnrollmentStatus;
        var previousDeviceId = persona.DeviceAssignedId;

        // Resetear campos de enrollment
        persona.EnrollmentStatus = EnrollmentStatus.Pending;
        persona.PinCode = null;
        persona.EnrolledAt = null;
        persona.EnrolledBy = null;
        persona.DeviceAssignedId = null;  // Limpiar dispositivo asignado

        // Desactivar el dispositivo en la tabla Devices
        if (!string.IsNullOrEmpty(previousDeviceId))
        {
            var device = await _context.Devices
                .FirstOrDefaultAsync(d => d.PhysicalDeviceId == previousDeviceId &&
                                         d.AssignedPersonaId == persona.PersonaId,
                                     cancellationToken);
            if (device != null)
            {
                device.AssignedPersonaId = null;
                device.IsActive = false;
                device.LastModified = DateTimeOffset.UtcNow;
                device.LastModifiedBy = _currentUser.PersonaId ?? "SYSTEM";

                _logger.LogInformation("Device {DeviceId} unassigned from persona {PersonaId}",
                    typeof(ResetPersonaEnrollmentCommandHandler), previousDeviceId, persona.PersonaId);
            }
        }

        // Si se pide, también limpiar fotos
        if (request.ClearPhotos)
        {
            persona.ProfilePhotoUrl = null;
            persona.ThumbnailUrl = null;
            persona.PhotoFileHash = null;
        }

        persona.LastModifiedBy = _currentUser.PersonaId ?? "SYSTEM";
        persona.LastModified = DateTimeOffset.UtcNow;

        await _context.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "Enrollment reset for persona {PersonaId}. Previous status: {PreviousStatus}. Photos cleared: {ClearPhotos}",
            typeof(ResetPersonaEnrollmentCommandHandler),
            request.PersonaId,
            previousStatus,
            request.ClearPhotos);

        return ResetPersonaEnrollmentResult.Success(request.PersonaId);
    }
}
