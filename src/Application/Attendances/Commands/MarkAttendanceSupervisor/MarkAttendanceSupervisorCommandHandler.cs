using CleanArchitecture.Application.Attendances.Commands.MarkAttendance;
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Enums;
using CleanArchitecture.Domain.Helpers;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Application.Attendances.Commands.MarkAttendanceSupervisor;

public class MarkAttendanceSupervisorCommandHandler : IRequestHandler<MarkAttendanceSupervisorCommand, AttendanceResult>
{
    private readonly IApplicationDbContext _context;
    private readonly ICurrentUserService _currentUserService;
    private readonly IAttendanceValidationService _validationService;
    private readonly IAppLogger _logger;
    private readonly IFeatureFlagService _featureFlags;

    public MarkAttendanceSupervisorCommandHandler(
        IApplicationDbContext context,
        ICurrentUserService currentUserService,
        IAttendanceValidationService validationService,
        IAppLogger logger,
        IFeatureFlagService featureFlags)
    {
        _context = context;
        _currentUserService = currentUserService;
        _validationService = validationService;
        _logger = logger;
        _featureFlags = featureFlags;
    }

    public async Task<AttendanceResult> Handle(MarkAttendanceSupervisorCommand request, CancellationToken cancellationToken)
    {
        try
        {
            _logger.LogInformation("Processing SUPERVISOR_ASSISTED attendance mark for Persona {PersonaId} by supervisor {SupervisorId}",
                typeof(MarkAttendanceSupervisorCommandHandler), request.PersonId, request.MarkedByPersonaId);

            // 1. Obtener usuario supervisor actual del JWT
            var currentUserIdString = _currentUserService.PersonaId;
            if (string.IsNullOrEmpty(currentUserIdString) || !Guid.TryParse(currentUserIdString, out var currentUserId))
            {
                return AttendanceResult.Failure("Authentication error");
            }

            // 2. Validar que el supervisor actual coincide con MarkedByPersonaId
            if (currentUserId != request.MarkedByPersonaId)
            {
                _logger.LogWarning("SUPERVISOR_ASSISTED attendance failed: Current user {CurrentUserId} != MarkedByPersonaId {MarkedByPersonaId}",
                    typeof(MarkAttendanceSupervisorCommandHandler), currentUserId, request.MarkedByPersonaId);
                return AttendanceResult.Failure("Unauthorized: You can only mark attendance as yourself");
            }

            // 3. Buscar Persona a quien se le marca asistencia CON su grupo
            var persona = await _context.Personas
                .Include(p => p.Group)
                .FirstOrDefaultAsync(p => p.PersonaId == request.PersonId &&
                                        p.TenantId == request.TenantId &&
                                        p.IsActive,
                                        cancellationToken);

            if (persona == null)
            {
                _logger.LogWarning("SUPERVISOR_ASSISTED attendance failed: Persona {PersonaId} not found or inactive for tenant {TenantId}",
                    typeof(MarkAttendanceSupervisorCommandHandler), request.PersonId, request.TenantId);
                return AttendanceResult.Failure("Person not found, inactive or not in tenant");
            }

            // 3.4. Gate de SupervisorMode.
            //
            // El chequeo va ACA y no con [RequiresFeature] sobre el command, por dos
            // razones. Primero, este endpoint es AllowAnonymous. Y segundo, el command
            // recibe TenantId en el body, o sea que lo elige el cliente: un gate
            // evaluado contra ese valor estaria midiendo lo que el cliente dice, no lo
            // que el servidor verifico.
            //
            // Se usa persona.TenantId, que es el valor que salio de la base. El lookup de
            // arriba ya filtra por request.TenantId, asi que en la practica coinciden —
            // esto es precision, no el cierre de un agujero activo: mandar el id de otra
            // empresa ya hacia fallar el lookup con "Person not found".
            if (!await _featureFlags.IsEnabledAsync(
                    persona.TenantId!.Value, TenantFeature.SupervisorMode, cancellationToken))
            {
                _logger.LogWarning("SUPERVISOR_ASSISTED attendance failed: feature disabled for tenant {TenantId}",
                    typeof(MarkAttendanceSupervisorCommandHandler), persona.TenantId);
                return AttendanceResult.Failure("Supervisor-assisted attendance is not enabled for this organization");
            }

            // 3.5. NUEVA VALIDACIÓN: Verificar que la persona tiene foto (requerido para SUPERVISOR_ASSISTED)
            if (string.IsNullOrEmpty(persona.ProfilePhotoUrl))
            {
                _logger.LogWarning("SUPERVISOR_ASSISTED attendance failed: Persona {PersonaId} has no photo uploaded",
                    typeof(MarkAttendanceSupervisorCommandHandler), request.PersonId);
                return AttendanceResult.Failure("Photo required for supervisor-assisted attendance");
            }

            // 4. Buscar supervisor - debe tener rol LEADER y estar asignado al grupo
            Persona? supervisorPersona = null;

            // Primero buscar en Personas (supervisor que también está en el mismo grupo)
            supervisorPersona = await _context.Personas
                .Include(p => p.PersonaRoles!)
                    .ThenInclude(pr => pr.Role)
                .FirstOrDefaultAsync(p => p.PersonaId == request.MarkedByPersonaId &&
                                        p.GroupId == persona.GroupId &&
                                        p.IsActive,
                                        cancellationToken);

            if (supervisorPersona == null)
            {
                // Si no está en el mismo grupo, verificar si es Director o Leader del grupo
                var isGroupLeader = await _context.Groups
                    .AnyAsync(g => g.GroupId == persona.GroupId &&
                                  (g.DirectorPersonaId == request.MarkedByPersonaId || g.LeaderPersonaId == request.MarkedByPersonaId) &&
                                  g.IsActive,
                                  cancellationToken);

                if (isGroupLeader)
                {
                    supervisorPersona = await _context.Personas
                        .Include(p => p.PersonaRoles!)
                            .ThenInclude(pr => pr.Role)
                        .FirstOrDefaultAsync(p => p.PersonaId == request.MarkedByPersonaId && p.IsActive, cancellationToken);
                }
            }

            if (supervisorPersona == null)
            {
                _logger.LogWarning("SUPERVISOR_ASSISTED attendance failed: Supervisor {SupervisorId} not found or not authorized for group of persona {PersonaId}",
                    typeof(MarkAttendanceSupervisorCommandHandler), request.MarkedByPersonaId, request.PersonId);
                return AttendanceResult.Failure("Supervisor not found or not authorized for this person's group");
            }

            // 5. Validar que el supervisor tiene rol LEADER
            if (!supervisorPersona.HasRole("LEADER"))
            {
                _logger.LogWarning("SUPERVISOR_ASSISTED attendance failed: Persona {SupervisorId} does not have LEADER role",
                    typeof(MarkAttendanceSupervisorCommandHandler), request.MarkedByPersonaId);
                return AttendanceResult.Failure("Insufficient permissions: LEADER role required");
            }

            // 6. Validar que la persona NO esté configurada para SELF_SERVICE
            if (persona.EnrollmentStatus == EnrollmentStatus.Enrolled && persona.EnrollmentMethod == "SELF")
            {
                _logger.LogWarning("SUPERVISOR_ASSISTED attendance failed: Persona {PersonaId} is configured for SELF_SERVICE mode",
                    typeof(MarkAttendanceSupervisorCommandHandler), request.PersonId);
                return AttendanceResult.Failure("Person is configured for self-service mode, cannot use supervisor assistance");
            }

            // ✅ Para SUPERVISOR_ASSISTED: Persona puede estar Pending, Enrolled-SUPERVISOR, o sin enrollment
            // El supervisor puede marcar asistencia en cualquier caso

            // 7. Validar dispositivo DEL SUPERVISOR (no cualquiera del tenant)
            var device = await _context.Devices
                .FirstOrDefaultAsync(d => d.PhysicalDeviceId == request.PhysicalDeviceId &&
                                        d.AssignedPersonaId == request.MarkedByPersonaId && // 🔑 DISPOSITIVO DEL SUPERVISOR
                                        d.IsActive,
                                        cancellationToken);

            if (device == null)
            {
                _logger.LogWarning("SUPERVISOR_ASSISTED attendance failed: Invalid device {PhysicalDeviceId} for supervisor {SupervisorId}",
                    typeof(MarkAttendanceSupervisorCommandHandler), request.PhysicalDeviceId, request.MarkedByPersonaId);
                return AttendanceResult.Failure("Este teléfono no está registrado a nombre del supervisor");
            }

            // 8. Verificar si está dentro del horario del turno asignado.
            //
            // Hora LOCAL de la empresa, no el UTC crudo: el turno se define en local y
            // compararlo contra UTC corre todo por el desfasaje de la zona.
            // Ver Domain/Helpers/HoraLocalDelTenant.cs.
            // La zona sale del tenant de la PERSONA, no de request.TenantId: este endpoint es
            // AllowAnonymous y el tenant del body lo elige el cliente, asi que usarlo dejaria
            // que el cliente eligiera la zona con la que se lo mide. Es el mismo criterio que
            // protege MarkAttendanceSupervisorFeatureGateTests.
            var tenantTimezone = await _context.Tenants
                .Where(t => t.TenantId == persona.TenantId!.Value)
                .Select(t => t.Timezone)
                .FirstOrDefaultAsync(cancellationToken);

            var horaLocal = HoraLocalDelTenant.Convertir(
                request.Timestamp, tenantTimezone, out var zonaValida);

            if (!zonaValida)
            {
                _logger.LogWarning(
                    "Tenant {TenantId} tiene la zona horaria '{Timezone}' sin reconocer; se compara contra el turno en UTC",
                    typeof(MarkAttendanceSupervisorCommandHandler), persona.TenantId!.Value, tenantTimezone ?? "(vacía)");
            }

            var attendanceTime = TimeOnly.FromDateTime(horaLocal);

            // Find schedule assignment — try today first, then yesterday (for night shifts)
            var scheduleAssignment = await FindScheduleAssignmentAsync(
                request.TenantId, request.PersonId, persona.GroupId!.Value,
                horaLocal, cancellationToken);

            // Determine correct WorkDate (night shift post-midnight → previous day)
            var attendanceDate = DateOnly.FromDateTime(horaLocal);
            if (scheduleAssignment?.ShiftTemplate != null)
            {
                var shiftForDate = scheduleAssignment.ShiftTemplate;
                attendanceDate = ShiftTimeHelper.DetermineWorkDate(horaLocal, shiftForDate.StartTime, shiftForDate.EndTime);
            }

            // Determinar si requiere aprobación (fuera de horario)
            var requiresApproval = false;
            TimeOnly? expectedStartTime = null;
            TimeOnly? expectedEndTime = null;
            string? shiftName = null;

            if (scheduleAssignment?.ShiftTemplate != null)
            {
                var shift = scheduleAssignment.ShiftTemplate;
                expectedStartTime = shift.StartTime;
                expectedEndTime = shift.EndTime;
                shiftName = shift.Name;

                var toleranceMinutes = 120;

                if (!ShiftTimeHelper.IsTimeWithinShiftWithTolerance(
                    attendanceTime, shift.StartTime, shift.EndTime, toleranceMinutes))
                {
                    requiresApproval = true;
                    _logger.LogInformation("Attendance requires approval: {Type} at {Time} outside shift {ShiftName} ({Start}-{End})",
                        typeof(MarkAttendanceSupervisorCommandHandler), request.AttendanceType, attendanceTime, shiftName, shift.StartTime, shift.EndTime);
                }
            }

            // 8.5. Validación de geolocalización
            var geoResult = await _validationService.ValidateGeolocationAsync(
                request.TenantId,
                persona.GroupId!.Value,
                request.Latitude,
                request.Longitude,
                request.GeoAccuracy ?? 0,
                cancellationToken);

            string? scheduleApprovalReason = requiresApproval
                ? $"Marcaje fuera de horario del turno {shiftName} ({expectedStartTime}-{expectedEndTime})"
                : null;

            if (geoResult.RequiresApproval)
            {
                requiresApproval = true;
            }

            // Merge approval reasons
            string? approvalReason = null;
            if (requiresApproval)
            {
                var reasons = new[] { scheduleApprovalReason, geoResult.ApprovalReason }
                    .Where(r => !string.IsNullOrEmpty(r));
                approvalReason = string.Join(" | ", reasons);
            }

            // 9. Crear marcaje
            var attendance = new Attendance
            {
                AttendanceId = Guid.NewGuid(),
                TenantId = request.TenantId,
                PersonaId = request.PersonId,
                MarkedByPersonaId = request.MarkedByPersonaId,
                PhysicalDeviceId = request.PhysicalDeviceId,
                GroupId = persona.GroupId!.Value,
                LocationId = geoResult.LocationId,
                ModeId = 2, // Supervisor-Assisted Mode
                AttendanceType = request.AttendanceType,
                Timestamp = DateTime.SpecifyKind(request.Timestamp, DateTimeKind.Utc),
                GeoLat = request.Latitude,
                GeoLng = request.Longitude,
                GeoAccuracy = GeoAcotado.Precision(request.GeoAccuracy ?? 0),

                IsGeoValid = geoResult.IsGeoValid,
                GeoRadiusUsed = geoResult.GeoRadiusUsed,
                GeoDistanceMeters = GeoAcotado.Distancia(geoResult.GeoDistanceMeters),
                AuthenticationMethod = request.AuthenticationMethod,
                // Lo que manda el cliente es una AFIRMACION del cliente, no una medicion del
                // servidor. Guardarla en esta columna la haria pasar por lo segundo.
                BiometricConfidence = null,
                // Lo que el cliente dice sobre su propio control biometrico no es una
                // verificacion del servidor. Ver Attendance.BiometricPassed.
                BiometricPassed = null,

                Status = requiresApproval ? AttendanceStatus.PendingApproval : AttendanceStatus.Synced,
                RequiresApproval = requiresApproval,
                ApprovalReason = approvalReason,
                SyncedAt = request.IsOfflineSync ? null : DateTime.UtcNow,

                Created = DateTime.UtcNow,
                CreatedBy = supervisorPersona.Email
            };

            _context.Attendances.Add(attendance);

            // 10. Actualizar LastSeen del dispositivo del supervisor
            device.LastSeen = DateTime.UtcNow;
            device.LastModified = DateTime.UtcNow;
            device.LastModifiedBy = "SUPERVISOR_ATTENDANCE_SYSTEM";

            await _context.SaveChangesAsync(cancellationToken);

            // 11. Crear estado de respuesta con info del turno
            var updatedState = new AttendanceStateDto
            {
                PersonId = request.PersonId,
                CurrentState = request.AttendanceType switch
                {
                    AttendanceType.CheckIn => AttendanceCurrentState.IN,
                    AttendanceType.CheckOut => AttendanceCurrentState.OUT,
                    AttendanceType.BreakStart => AttendanceCurrentState.BREAK,
                    AttendanceType.BreakEnd => AttendanceCurrentState.IN,
                    _ => AttendanceCurrentState.OUT
                },
                LastUpdate = request.Timestamp,
                SessionCount = 1,
                TotalWorkedMinutes = 0,
                LastCheckInTime = request.AttendanceType == AttendanceType.CheckIn ? request.Timestamp : null,
                LastCheckOutTime = request.AttendanceType == AttendanceType.CheckOut ? request.Timestamp : null,
                WorkDate = attendanceDate,
                IsScheduledToWork = scheduleAssignment != null,
                ScheduleStatus = requiresApproval ? "PENDING_APPROVAL" : (scheduleAssignment != null ? "ON_SCHEDULE" : "NO_SCHEDULE"),
                ExpectedStartTime = expectedStartTime?.ToString("HH:mm"),
                ExpectedEndTime = expectedEndTime?.ToString("HH:mm"),
                ShiftName = shiftName,
                ShiftCode = scheduleAssignment?.ShiftTemplate?.Code
            };

            _logger.LogInformation("SUPERVISOR_ASSISTED attendance marked successfully for Persona {PersonaId} by leader {SupervisorId}, ID: {AttendanceId}",
                typeof(MarkAttendanceSupervisorCommandHandler), request.PersonId, request.MarkedByPersonaId, attendance.AttendanceId);

            return AttendanceResult.Success(attendance.AttendanceId, new List<ValidationResultDto>(), updatedState);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error marking SUPERVISOR_ASSISTED attendance for Persona {PersonaId} by supervisor {SupervisorId}",
                typeof(MarkAttendanceSupervisorCommandHandler), request.PersonId, request.MarkedByPersonaId);
            return AttendanceResult.Failure("Internal system error");
        }
    }

    private async Task<ScheduleAssignment?> FindScheduleAssignmentAsync(
        Guid tenantId, Guid personId, Guid groupId,
        DateTime horaLocal, CancellationToken ct)
    {
        var date = DateOnly.FromDateTime(horaLocal);
        var time = TimeOnly.FromDateTime(horaLocal);

        var assignment = await FindAssignmentForDate(tenantId, personId, groupId, date, ct);

        if (assignment?.ShiftTemplate != null)
            return assignment;

        // If early morning and no assignment, check previous day for night shift
        if (time.Hour < 12)
        {
            var prevDate = date.AddDays(-1);
            var prevAssignment = await FindAssignmentForDate(tenantId, personId, groupId, prevDate, ct);

            if (prevAssignment?.ShiftTemplate != null &&
                ShiftTimeHelper.CrossesMidnight(prevAssignment.ShiftTemplate.StartTime, prevAssignment.ShiftTemplate.EndTime))
            {
                return prevAssignment;
            }
        }

        return assignment;
    }

    private async Task<ScheduleAssignment?> FindAssignmentForDate(
        Guid tenantId, Guid personId, Guid groupId,
        DateOnly date, CancellationToken ct)
    {
        var workDayOfWeek = DiaDeTrabajo.De(date);

        return await _context.ScheduleAssignments
            .Include(sa => sa.ShiftTemplate)
            .Where(sa => sa.TenantId == tenantId &&
                        sa.IsActive &&
                        sa.DayOfWeek == workDayOfWeek &&
                        (sa.EffectiveFrom <= date) &&
                        (sa.EffectiveTo == null || sa.EffectiveTo >= date) &&
                        (sa.PersonaId == personId ||
                         (sa.PersonaId == null && sa.GroupId == groupId)))
            .OrderByDescending(sa => sa.PersonaId != null)
            .ThenByDescending(sa => sa.Priority)
            .FirstOrDefaultAsync(ct);
    }
}
