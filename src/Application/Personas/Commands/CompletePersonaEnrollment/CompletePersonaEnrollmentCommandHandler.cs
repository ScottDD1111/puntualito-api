using CleanArchitecture.Application.Common.Seguridad;
using CleanArchitecture.Application.Common.Dispositivos;
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Application.Personas.Commands.CompletePersonaEnrollment;

public class CompletePersonaEnrollmentCommandHandler : IRequestHandler<CompletePersonaEnrollmentCommand, CompletePersonaEnrollmentResult>
{
    private readonly IApplicationDbContext _context;
    private readonly IAppLogger _logger;
    private readonly ICurrentUserService _currentUserService;

    public CompletePersonaEnrollmentCommandHandler(
        IApplicationDbContext context,
        IAppLogger logger,
        ICurrentUserService currentUserService)
    {
        _context = context;
        _logger = logger;
        _currentUserService = currentUserService;
    }

    public async Task<CompletePersonaEnrollmentResult> Handle(CompletePersonaEnrollmentCommand request, CancellationToken cancellationToken)
    {
        try
        {
            // El celular es opcional en el contrato, pero sin el la persona queda enrolada y
            // SIN poder fichar: el marcaje exige un dispositivo autorizado. Se avisa solo cuando
            // falta, que es la unica situacion accionable; loguear cada enrolamiento normal seria
            // ruido. (Aca habia un volcado del request a un archivo con la ruta absoluta del
            // disco de un desarrollador: diagnostico temporal de un bug ya resuelto.)
            if (string.IsNullOrEmpty(request.PhysicalDeviceId))
            {
                _logger.LogWarning("Enrolamiento de la persona {PersonaId} sin PhysicalDeviceId: va a quedar sin poder fichar",
                    typeof(CompletePersonaEnrollmentCommandHandler), request.PersonaId);
            }

            // 1. Buscar la persona
            var persona = await _context.Personas
                .FirstOrDefaultAsync(p => p.PersonaId == request.PersonaId && p.IsActive, cancellationToken);

            if (persona == null)
            {
                _logger.LogWarning("Complete enrollment failed: Persona not found {PersonaId}",
                    typeof(CompletePersonaEnrollmentCommandHandler), request.PersonaId);
                return CompletePersonaEnrollmentResult.Failure("Persona no encontrada o inactiva");
            }

            // 2. Validar que la persona no esté ya enrolled (a menos que sea re-enrollment explícito)
            if (persona.EnrollmentStatus == EnrollmentStatus.Enrolled)
            {
                _logger.LogInformation("Re-enrollment requested for persona {PersonaId}",
                    typeof(CompletePersonaEnrollmentCommandHandler), request.PersonaId);
                // Permitir re-enrollment - no retornar error
            }

            // 3. Validar que el PIN no esté vacío
            if (string.IsNullOrWhiteSpace(request.PinCode))
            {
                _logger.LogWarning("Complete enrollment failed: Empty PIN for persona {PersonaId}",
                    typeof(CompletePersonaEnrollmentCommandHandler), request.PersonaId);
                return CompletePersonaEnrollmentResult.Failure("El código PIN es requerido");
            }

            // 4. VALIDACIÓN DE AUTORIZACIÓN: Verificar que el usuario autenticado sea la misma persona
            var currentPersonaIdString = _currentUserService.PersonaId;
            if (string.IsNullOrEmpty(currentPersonaIdString) || !Guid.TryParse(currentPersonaIdString, out var currentPersonaId))
            {
                _logger.LogWarning("Complete enrollment failed: Invalid or missing current persona ID for {PersonaId}",
                    typeof(CompletePersonaEnrollmentCommandHandler), request.PersonaId);
                return CompletePersonaEnrollmentResult.Failure("Error de autenticación");
            }

            // Solo puede completar su propio enrollment (a menos que sea supervisor/admin)
            var currentPersona = await _context.Personas
                .Include(p => p.PersonaRoles)
                    .ThenInclude(pr => pr.Role)
                .FirstOrDefaultAsync(p => p.PersonaId == currentPersonaId, cancellationToken);

            var isSupervisorOrAdmin = currentPersona?.PersonaRoles?.Any(pr =>
                pr.IsActive &&
                pr.Role != null &&
                (pr.Role.RoleKey == "SUPER_ADMIN" ||
                 pr.Role.RoleKey == "ADMIN" ||
                 pr.Role.RoleKey == "DIRECTOR" ||
                 pr.Role.RoleKey == "LEADER")) == true;

            if (request.PersonaId != currentPersonaId && !isSupervisorOrAdmin)
            {
                _logger.LogWarning("Complete enrollment failed: Persona {CurrentPersonaId} attempted to enroll persona {TargetPersonaId}",
                    typeof(CompletePersonaEnrollmentCommandHandler), currentPersonaId, request.PersonaId);
                return CompletePersonaEnrollmentResult.Failure("No autorizado: Solo puedes completar tu propio enrollment");
            }

            // 5. Validar que la persona tenga acceso móvil
            if (!persona.HasMobileAccess)
            {
                _logger.LogWarning("Complete enrollment failed: Persona {PersonaId} does not have mobile access",
                    typeof(CompletePersonaEnrollmentCommandHandler), request.PersonaId);
                return CompletePersonaEnrollmentResult.Failure("Acceso móvil no autorizado");
            }

            // 6. Actualizar el enrollment de la persona
            var enrolledAt = DateTime.UtcNow;

            persona.EnrollmentStatus = EnrollmentStatus.Enrolled;
            persona.EnrollmentMethod = request.EnrollmentMethod ?? "SELF";
            // El cliente hashea, pero el servidor hashea de nuevo con sal propia: el valor
            // guardado no tiene que servir para loguearse.
            // Ver Application/Common/Seguridad/HashDePin.cs.
            persona.PinCode = HashDePin.Proteger(request.PinCode);
            persona.EnrolledAt = enrolledAt;
            persona.EnrolledBy = currentPersonaId;
            persona.LastModified = DateTimeOffset.UtcNow;
            persona.LastModifiedBy = currentPersona?.Email ?? "SYSTEM";

            // 7. Vincular el celular.
            //
            // Esto era una asignacion directa a persona.DeviceAssignedId mas un alta en Devices
            // filtrada por empresa, y violaba los TRES indices unicos que cubren ese vinculo: se
            // caia con SqlException 2601 y el catch de abajo la convertia en un
            // "Ocurrio un error durante el enrollment" generico, sin rastro para el que lo sufria.
            // El caso mas comun que rompia era el mas trivial: el empleado cambia de celular.
            //
            // El detalle de las tres restricciones esta en VinculoDeDispositivo.
            if (!string.IsNullOrEmpty(request.PhysicalDeviceId))
            {
                await VinculoDeDispositivo.VincularAsync(
                    _context,
                    _logger,
                    persona,
                    request.PhysicalDeviceId,
                    currentPersona?.Email ?? "SYSTEM",
                    DateTime.UtcNow,
                    cancellationToken,
                    platform: request.DeviceInfo?.Platform,
                    origen: typeof(CompletePersonaEnrollmentCommandHandler));
            }

            await _context.SaveChangesAsync(cancellationToken);

            var platform = request.DeviceInfo?.Platform ?? "Unknown";
            var version = request.DeviceInfo?.Version ?? "Unknown";
            var method = request.EnrollmentMethod ?? "SELF";

            _logger.LogInformation("Persona {PersonaId} completed enrollment successfully. Method: {Method}. Device: {Platform} {Version}",
                typeof(CompletePersonaEnrollmentCommandHandler), request.PersonaId, method, platform, version);

            return CompletePersonaEnrollmentResult.Success(request.PersonaId, enrolledAt);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error completing enrollment for persona {PersonaId}",
                typeof(CompletePersonaEnrollmentCommandHandler), request.PersonaId);
            return CompletePersonaEnrollmentResult.Failure("Ocurrió un error durante el enrollment");
        }
    }
}
