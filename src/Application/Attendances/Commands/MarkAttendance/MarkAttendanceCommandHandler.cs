using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Enums;
using CleanArchitecture.Domain.Helpers;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Application.Attendances.Commands.MarkAttendance;

public class MarkAttendanceCommandHandler : IRequestHandler<MarkAttendanceCommand, AttendanceResult>
{
    /// <summary>
    /// Ventana dentro de la cual dos marcas iguales de la misma persona se consideran la misma.
    /// Corta: tiene que atrapar el doble toque y el reintento, no un reingreso legitimo.
    /// </summary>
    private const int VentanaDeIdempotenciaEnMinutos = 2;

    private readonly IApplicationDbContext _context;
    private readonly ICurrentUserService _currentUserService;
    private readonly IGroupModeService _groupModeService;
    private readonly IDailyAttendanceService _dailyAttendanceService;
    private readonly IAttendanceValidationService _validationService;
    private readonly IAppLogger _logger;

    public MarkAttendanceCommandHandler(
        IApplicationDbContext context,
        ICurrentUserService currentUserService,
        IGroupModeService groupModeService,
        IDailyAttendanceService dailyAttendanceService,
        IAttendanceValidationService validationService,
        IAppLogger logger)
    {
        _context = context;
        _currentUserService = currentUserService;
        _groupModeService = groupModeService;
        _dailyAttendanceService = dailyAttendanceService;
        _validationService = validationService;
        _logger = logger;
    }

    public async Task<AttendanceResult> Handle(MarkAttendanceCommand request, CancellationToken cancellationToken)
    {
        try
        {
            _logger.LogInformation("Processing attendance mark for Persona {PersonaId}",
                typeof(MarkAttendanceCommandHandler), request.PersonId);

            // 1. Obtener usuario actual del JWT
            var currentUserIdString = _currentUserService.PersonaId;
            if (string.IsNullOrEmpty(currentUserIdString) || !Guid.TryParse(currentUserIdString, out var currentUserId))
            {
                return AttendanceResult.Failure("Authentication error");
            }

            // 2. Buscar Persona y validar que pertenece al usuario autenticado
            var persona = await _context.Personas
                .Include(p => p.Group)
                    .ThenInclude(g => g != null ? g.Mode : null)
                .FirstOrDefaultAsync(p => p.PersonaId == request.PersonId &&
                                        p.PersonaId == currentUserId && // User is marking their own attendance
                                        p.IsActive,
                                        cancellationToken);

            if (persona?.Group == null)
            {
                _logger.LogWarning("Attendance failed: Persona {PersonaId} not found, unauthorized, or has no group assigned for user {UserId}",
                    typeof(MarkAttendanceCommandHandler), request.PersonId, currentUserId);
                return AttendanceResult.Failure("No encontramos a la persona, o no coincide con la sesión");
            }

            // 2.5. Validar modo del grupo y permisos de marcaje
            var groupConfig = await _groupModeService.GetGroupConfigAsync(persona.GroupId!.Value, cancellationToken);

            if (!groupConfig.HasModeAssigned)
            {
                _logger.LogWarning("Attendance failed: Group {GroupId} has no mode assigned",
                    typeof(MarkAttendanceCommandHandler), persona.GroupId);
                return AttendanceResult.Failure("El grupo todavía no tiene configurado cómo se ficha");
            }

            // Validar según modo del grupo
            var modeValidationResult = ValidateAttendanceForGroupMode(persona, groupConfig);
            if (!modeValidationResult.IsValid)
            {
                _logger.LogWarning("Attendance failed for Persona {PersonaId}: {Reason}",
                    typeof(MarkAttendanceCommandHandler), request.PersonId, modeValidationResult.ErrorMessage);
                return AttendanceResult.Failure(modeValidationResult.ErrorMessage);
            }

            _logger.LogInformation("Processing {GroupMode} attendance for Persona {PersonaId}",
                typeof(MarkAttendanceCommandHandler), groupConfig.GroupMode ?? "UNKNOWN", request.PersonId);

            // 3. Validar dispositivo (optional - basic check)
            var device = await _context.Devices
                .FirstOrDefaultAsync(d => d.PhysicalDeviceId == request.PhysicalDeviceId &&
                                        d.AssignedPersonaId == currentUserId &&
                                        d.IsActive,
                                        cancellationToken);

            if (device == null)
            {
                _logger.LogWarning("Attendance failed: Invalid device {PhysicalDeviceId} for user {UserId}",
                    typeof(MarkAttendanceCommandHandler), request.PhysicalDeviceId, currentUserId);
                return AttendanceResult.Failure("Este teléfono no está registrado a tu nombre. Pedile a la empresa un código para activarlo de nuevo");
            }

            // 4. Obtener ModeId dinámicamente según el modo del grupo
            var modeId = await GetModeIdForGroup(persona.GroupId.Value, cancellationToken);

            // 4.5. Verificar si está dentro del horario del turno asignado.
            //
            // El turno se define en hora LOCAL y la marca llega en UTC, así que todo lo que se
            // compare contra el turno —la hora, la fecha y el día de la semana— tiene que salir
            // de la hora local de la empresa. Comparar el UTC crudo corría todo por el desfasaje
            // de la zona y mandaba toda salida normal a aprobación manual.
            // Ver Domain/Helpers/HoraLocalDelTenant.cs.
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
                    typeof(MarkAttendanceCommandHandler), persona.TenantId!.Value, tenantTimezone ?? "(vacía)");
            }

            var attendanceTime = TimeOnly.FromDateTime(horaLocal);

            // Find schedule assignment — try today first, then yesterday (for night shifts)
            var scheduleAssignment = await FindScheduleAssignmentAsync(
                persona.TenantId!.Value, request.PersonId, persona.GroupId!.Value,
                horaLocal, cancellationToken);

            // Determine correct WorkDate (night shift post-midnight → previous day)
            var workDate = DateOnly.FromDateTime(horaLocal);
            if (scheduleAssignment?.ShiftTemplate != null)
            {
                var shift = scheduleAssignment.ShiftTemplate;
                workDate = ShiftTimeHelper.DetermineWorkDate(horaLocal, shift.StartTime, shift.EndTime);
            }

            var requiresApproval = false;
            string? approvalReason = null;

            if (scheduleAssignment?.ShiftTemplate != null)
            {
                var shift = scheduleAssignment.ShiftTemplate;
                var toleranceMinutes = 120; // 2 horas de tolerancia

                if (!ShiftTimeHelper.IsTimeWithinShiftWithTolerance(
                    attendanceTime, shift.StartTime, shift.EndTime, toleranceMinutes))
                {
                    requiresApproval = true;
                    approvalReason = $"Marcaje fuera de horario del turno {shift.Name} ({shift.StartTime:hh\\:mm tt}-{shift.EndTime:hh\\:mm tt})";
                }
            }

            // 4.6. Validación de geolocalización
            var geoResult = await _validationService.ValidateGeolocationAsync(
                persona.TenantId!.Value,
                persona.GroupId!.Value,
                request.GeoLat,
                request.GeoLng,
                request.GeoAccuracy ?? 0,
                cancellationToken);

            if (geoResult.RequiresApproval)
            {
                requiresApproval = true;
                approvalReason = string.IsNullOrEmpty(approvalReason)
                    ? geoResult.ApprovalReason
                    : $"{approvalReason} | {geoResult.ApprovalReason}";
            }

            // 4.8. Idempotencia: la misma marca repetida NO crea una fila nueva.
            //
            // POR QUE: se verifico que tres CheckIn de la misma persona en 40 segundos se
            // guardaban los tres, sin un solo aviso. Pasa de verdad —el empleado aprieta dos
            // veces porque no vio el cartel, o el movil reintenta una marca que si habia
            // llegado— y deja el resumen contando sesiones que no existieron.
            //
            // NO se rechaza, se devuelve la marca que YA estaba. Rechazar haria que el movil,
            // que reintenta los pendientes sin tope de intentos, la mande para siempre.
            //
            // La ventana es corta a proposito. AttendanceValidationService.ValidateDuplicateAsync
            // usa 30 minutos y por eso NO se usa: con 30, una salida 08:20 y un reingreso 08:25
            // se tomarian como duplicado. Ademas falla cerrado, al revés del criterio del geo.
            var desde = request.Timestamp.AddMinutes(-VentanaDeIdempotenciaEnMinutos);
            var hasta = request.Timestamp.AddMinutes(VentanaDeIdempotenciaEnMinutos);

            var marcaPrevia = await _context.Attendances
                .Where(a => a.PersonaId == request.PersonId
                         && a.AttendanceType == request.AttendanceType
                         && a.Status != AttendanceStatus.Cancelled
                         && !a.Archived
                         && a.Timestamp >= desde
                         && a.Timestamp <= hasta)
                .OrderByDescending(a => a.Timestamp)
                .FirstOrDefaultAsync(cancellationToken);

            var avisos = new List<ValidationResultDto>();
            Attendance attendance;

            if (marcaPrevia is not null)
            {
                attendance = marcaPrevia;

                avisos.Add(new ValidationResultDto
                {
                    ValidationType = AttendanceValidationType.DUPLICATE_CHECK,
                    IsValid = true,
                    Message = "Esta marca ya estaba registrada; no se duplicó.",
                    Score = 1.0m,
                    Details = $"AttendanceId: {marcaPrevia.AttendanceId}",
                });

                _logger.LogWarning(
                    "Marca repetida de la persona {PersonaId} ({Tipo}) a los {Segundos:F0} segundos: se devuelve la que ya estaba, {AttendanceId}",
                    typeof(MarkAttendanceCommandHandler), request.PersonId, request.AttendanceType,
                    Math.Abs((request.Timestamp - marcaPrevia.Timestamp).TotalSeconds), marcaPrevia.AttendanceId);
            }
            else
            {
            // 5. Crear marcaje según modo del grupo
            attendance = new Attendance
            {
                AttendanceId = Guid.NewGuid(),
                TenantId = persona.TenantId!.Value,
                PersonaId = request.PersonId,
                MarkedByPersonaId = currentUserId,
                PhysicalDeviceId = request.PhysicalDeviceId,
                GroupId = persona.GroupId!.Value,
                LocationId = geoResult.LocationId,
                ModeId = modeId,
                AttendanceType = request.AttendanceType,
                Timestamp = DateTime.SpecifyKind(request.Timestamp, DateTimeKind.Utc),
                GeoLat = request.GeoLat,
                GeoLng = request.GeoLng,
                GeoAccuracy = GeoAcotado.Precision(request.GeoAccuracy ?? 0),

                IsGeoValid = geoResult.IsGeoValid,
                GeoRadiusUsed = geoResult.GeoRadiusUsed,
                GeoDistanceMeters = GeoAcotado.Distancia(geoResult.GeoDistanceMeters),
                AuthenticationMethod = request.AuthenticationMethod,
                // NULL y no un numero: el servidor no verifica biometria. Ver Attendance.
                BiometricConfidence = null,
                BiometricThresholdUsed = null,
                BiometricPassed = null,

                // Si está fuera de horario o fuera de radio (strict), requiere aprobación
                Status = requiresApproval ? AttendanceStatus.PendingApproval : AttendanceStatus.Synced,
                RequiresApproval = requiresApproval,
                ApprovalReason = approvalReason,
                SyncedAt = DateTime.UtcNow,

                Created = DateTime.UtcNow,
                CreatedBy = persona.Email ?? "system"
            };

            _context.Attendances.Add(attendance);
            }

            // 6. Actualizar LastSeen del dispositivo
            device.LastSeen = DateTime.UtcNow;
            device.LastModified = DateTime.UtcNow;
            device.LastModifiedBy = "ATTENDANCE_SYSTEM";

            await _context.SaveChangesAsync(cancellationToken);

            _logger.LogInformation("{GroupMode} attendance marked successfully for Persona {PersonaId}, ID: {AttendanceId}, RequiresApproval: {RequiresApproval}",
                typeof(MarkAttendanceCommandHandler), groupConfig.GroupMode ?? "UNKNOWN", request.PersonId, attendance.AttendanceId, requiresApproval);

            // 7. Actualizar resumen diario y calcular métricas de horario (no-crítico)
            var scheduleStatus = "NO_SCHEDULE";
            DailyAttendanceSummary? dailySummary = null;

            try
            {
                dailySummary = await _dailyAttendanceService.UpdateDailySummaryAsync(
                    request.PersonId, workDate, cancellationToken);

                if (requiresApproval)
                {
                    scheduleStatus = "PENDING_APPROVAL";
                }
                else if (dailySummary.IsScheduledToWork)
                {
                    if (dailySummary.WasOnTime)
                        scheduleStatus = dailySummary.MinutesEarly > 0 ? "EARLY" : "ON_TIME";
                    else if (dailySummary.WasLate)
                        scheduleStatus = "LATE";
                }

                _logger.LogInformation("Attendance schedule validation: Status={Status}, Late={Late}min, Shift={Shift}",
                    typeof(MarkAttendanceCommandHandler), scheduleStatus, dailySummary.MinutesLate, dailySummary.ResolvedShiftTemplate?.Name ?? "N/A");
            }
            catch (Exception summaryEx)
            {
                _logger.LogWarning("Failed to update daily summary for Persona {PersonaId} on {WorkDate}: {Error}",
                    typeof(MarkAttendanceCommandHandler), request.PersonId, workDate, summaryEx.Message);
            }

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
                TotalWorkedMinutes = dailySummary?.MinutesWorked ?? 0,
                LastCheckInTime = request.AttendanceType == AttendanceType.CheckIn ? request.Timestamp : null,
                LastCheckOutTime = request.AttendanceType == AttendanceType.CheckOut ? request.Timestamp : null,
                WorkDate = workDate,

                // Schedule validation info
                IsScheduledToWork = dailySummary?.IsScheduledToWork ?? false,
                ScheduleStatus = scheduleStatus,
                MinutesLate = dailySummary?.MinutesLate ?? 0,
                MinutesEarly = dailySummary != null && dailySummary.MinutesEarly > 0 ? dailySummary.MinutesEarly : 0,
                ExpectedStartTime = dailySummary?.ExpectedStartTime?.ToString("HH:mm"),
                ExpectedEndTime = dailySummary?.ExpectedEndTime?.ToString("HH:mm"),
                ShiftName = dailySummary?.ResolvedShiftTemplate?.Name,
                ShiftCode = dailySummary?.ResolvedShiftTemplate?.Code
            };

            return AttendanceResult.Success(attendance.AttendanceId, avisos, updatedState);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error marking attendance for Persona {PersonaId}",
                typeof(MarkAttendanceCommandHandler), request.PersonId);
            return AttendanceResult.Failure("Internal system error");
        }
    }

    private (bool IsValid, string ErrorMessage) ValidateAttendanceForGroupMode(
        Persona persona,
        GroupModeConfigDto groupConfig)
    {
        return groupConfig.GroupMode switch
        {
            "SELF_SERVICE" => ValidateSelfServiceAttendance(persona),
            "SUPERVISOR_ASSISTED" => ValidateSupervisorAssistedAttendance(persona),
            _ => (false, "Unsupported group mode for attendance")
        };
    }

    private (bool IsValid, string ErrorMessage) ValidateSelfServiceAttendance(Persona persona)
    {
        if (persona.EnrollmentStatus != EnrollmentStatus.Enrolled)
        {
            return (false, "Complete onboarding required for self-service attendance");
        }

        if (persona.EnrollmentMethod != "SELF")
        {
            return (false, "Self-service enrollment required for this attendance method");
        }

        return (true, string.Empty);
    }

    private (bool IsValid, string ErrorMessage) ValidateSupervisorAssistedAttendance(Persona persona)
    {
        if (string.IsNullOrEmpty(persona.ProfilePhotoUrl))
        {
            return (false, "Photo required for supervisor-assisted attendance");
        }

        if (persona.EnrollmentStatus == EnrollmentStatus.Expired)
        {
            return (false, "Person enrollment has expired");
        }

        return (true, string.Empty);
    }

    private async Task<int> GetModeIdForGroup(Guid groupId, CancellationToken cancellationToken)
    {
        var group = await _context.Groups
            .Include(g => g.Mode)
            .FirstOrDefaultAsync(g => g.GroupId == groupId, cancellationToken);

        if (group?.Mode?.ModeId != null)
        {
            return group.Mode.ModeId;
        }

        return 1; // Default to SELF_SERVICE
    }

    /// <summary>
    /// Finds the schedule assignment for a timestamp, trying today's date first.
    /// If no assignment found and it's early morning (potential night shift checkout),
    /// also tries the previous day to find a midnight-crossing shift.
    /// </summary>
    private async Task<ScheduleAssignment?> FindScheduleAssignmentAsync(
        Guid tenantId, Guid personId, Guid groupId,
        DateTime horaLocal, CancellationToken ct)
    {
        var date = DateOnly.FromDateTime(horaLocal);
        var time = TimeOnly.FromDateTime(horaLocal);

        // Try today's schedule first
        var assignment = await FindAssignmentForDate(tenantId, personId, groupId, date, ct);

        if (assignment?.ShiftTemplate != null)
            return assignment;

        // If early morning (before noon) and no assignment found,
        // check previous day for a midnight-crossing shift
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
