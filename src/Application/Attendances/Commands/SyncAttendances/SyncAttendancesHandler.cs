using CleanArchitecture.Application.Common.Exceptions;
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Personas.Dtos;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Enums;
using CleanArchitecture.Domain.Helpers;
using Microsoft.Extensions.Logging;

public class SyncAttendancesHandler : IRequestHandler<SyncAttendancesCommand, AttendanceSyncResponse>
{
    private readonly IApplicationDbContext _context;
    private readonly IRolePermissionService _permissionService;
    private readonly IUser _currentUserService;
    private readonly IAttendanceValidationService _validationService;
    private readonly IDailyAttendanceService _dailyAttendanceService;
    private readonly ILogger<SyncAttendancesHandler> _logger;

    public SyncAttendancesHandler(
        IApplicationDbContext context,
        IRolePermissionService permissionService,
        IUser currentUserService,
        IAttendanceValidationService validationService,
        IDailyAttendanceService dailyAttendanceService,
        ILogger<SyncAttendancesHandler> logger)
    {
        _context = context;
        _permissionService = permissionService;
        _currentUserService = currentUserService;
        _validationService = validationService;
        _dailyAttendanceService = dailyAttendanceService;
        _logger = logger;
    }

    public async Task<AttendanceSyncResponse> Handle(SyncAttendancesCommand command, CancellationToken ct)
    {
        var response = new AttendanceSyncResponse
        {
            ServerTimestamp = DateTime.UtcNow
        };

        try
        {
            var currentUserId = _currentUserService.PersonaId;
            if (string.IsNullOrEmpty(currentUserId) || !Guid.TryParse(currentUserId, out var userGuid))
            {
                throw new UnauthorizedAccessException("Usuario no autenticado");
            }

            await ValidateSecurityConstraints(userGuid, command.Request);

            response.UploadResults = await ProcessPendingUploads(command.Request.PendingUploads, ct);

            var downloadData = await GetOptimizedDownloadData(
                command.Request.PersonId,
                command.Request.LastSyncTimestamp,
                ct);

            response.NewAttendances = downloadData.NewAttendances;
            response.UpdatedAttendances = downloadData.UpdatedAttendances;
            response.DeletedAttendanceIds = downloadData.DeletedAttendanceIds;

            // Get approval notifications (approved/rejected since last sync)
            response.ApprovalNotifications = await GetApprovalNotificationsAsync(
                command.Request.PersonId,
                command.Request.LastSyncTimestamp,
                ct);

            // Get updated schedule assignments
            var scheduleData = await GetScheduleAssignmentsAsync(
                command.Request.PersonId,
                ct);
            response.ScheduleAssignments = scheduleData.Assignments;
            response.ScheduleChanged = scheduleData.HasChanges;

            response.Metrics = CalculateMetrics(response);

            _logger.LogInformation("Sync completed for PersonId {PersonId}: {Metrics}",
                command.Request.PersonId, response.Metrics);

            return response;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Sync failed for PersonId {PersonId}", command.Request.PersonId);
            throw;
        }
    }

    private async Task ValidateSecurityConstraints(Guid userId, AttendanceSyncRequest request)
    {
        var currentUser = await _context.Personas
            .FirstOrDefaultAsync(u => u.PersonaId == userId);

        if (currentUser == null)
        {
            throw new UnauthorizedAccessException("Usuario actual no encontrado");
        }

        var person = await _context.Personas
            .FirstOrDefaultAsync(p => p.PersonaId == request.PersonId);

        if (person == null)
            throw new NotFoundException(request.PersonId.ToString(), "Person not found");

        // Cada uno sincroniza lo suyo; por otra persona, solo el dueño de la empresa o el
        // encargado del grupo.
        //
        // Antes esto preguntaba por el permiso "attendance:supervise", y era la UNICA llamada
        // a HasPermissionAsync en todo el backend. Ese metodo resolvia con un switch de tres
        // llaves hardcodeadas y devolvia false para cualquier otra, asi que la condicion nunca
        // podia dar true: NADIE podia sincronizar por otro, ni el dueño. Verificado contra el
        // servidor el 2026-10-11 (un ADMIN recibia "Cannot sync attendance for this person").
        //
        // El sistema de permisos se retiro por eso. El vocabulario quedo en
        // knowledge/vocabulario-de-permisos.md por si alguna vez vuelve.
        var canSyncForPerson = person.PersonaId == userId ||
                              await _permissionService.HasAnyRoleAsync(userId, "ADMIN", "LEADER");

        if (!canSyncForPerson)
            throw new UnauthorizedAccessException("Cannot sync attendance for this person");

        if (currentUser.TenantId != person.TenantId)
            throw new UnauthorizedAccessException("Tenant mismatch");

        // 🔄 CAMBIAR: DeviceKey → PhysicalDeviceId
        var hasValidDevice = await _context.Devices
            .AnyAsync(d => d.PhysicalDeviceId == request.PhysicalDeviceId &&
                          d.TenantId == person.TenantId &&
                          d.IsActive);

        if (!hasValidDevice)
            throw new UnauthorizedAccessException("Invalid or unauthorized device");
    }

    private async Task<List<SyncResultDto>> ProcessPendingUploads(
        List<AttendanceUploadDto> uploads,
        CancellationToken ct)
    {
        var results = new List<SyncResultDto>();

        foreach (var upload in uploads)
        {
            var result = new SyncResultDto
            {
                LocalId = upload.LocalId,
                ClientGeneratedId = upload.ClientGeneratedId,
                ProcessedAt = DateTime.UtcNow
            };

            try
            {
                if (upload.DeletedAt.HasValue)
                {
                    var existingRecord = await _context.Attendances
                        .FirstOrDefaultAsync(a => a.ClientGeneratedId == upload.ClientGeneratedId, ct);

                    if (existingRecord != null)
                    {
                        existingRecord.DeletedAt = upload.DeletedAt;
                        existingRecord.DeletionReason = upload.DeletionReason;
                        existingRecord.LastModified = DateTimeOffset.UtcNow;

                        result.Status = SyncResultStatus.Success;
                        result.ServerId = existingRecord.AttendanceId;
                        results.Add(result);
                        continue;
                    }
                    else
                    {
                        result.Status = SyncResultStatus.ValidationFailed;
                        result.ErrorMessage = "Cannot delete non-existent record";
                        results.Add(result);
                        continue;
                    }
                }

                var existingByClientId = await _context.Attendances
                    .FirstOrDefaultAsync(a => a.ClientGeneratedId == upload.ClientGeneratedId, ct);

                if (existingByClientId != null)
                {
                    result.Status = SyncResultStatus.Duplicate;
                    result.ServerId = existingByClientId.AttendanceId;
                    result.ErrorMessage = "Already processed (by ClientGeneratedId)";
                    results.Add(result);
                    continue;
                }

                var duplicate = await _context.Attendances
                    .FirstOrDefaultAsync(a =>
                        a.PersonaId == upload.PersonId &&
                        a.Timestamp == upload.Timestamp &&
                        a.AttendanceType == upload.AttendanceType &&
                        a.DeletedAt == null, ct);

                if (duplicate != null)
                {
                    result.Status = SyncResultStatus.Duplicate;
                    result.ServerId = duplicate.AttendanceId;
                    result.ErrorMessage = "Duplicate by timestamp/person/type";
                    results.Add(result);
                    continue;
                }

                var validationResult = ValidateUpload(upload);
                if (!validationResult.IsValid)
                {
                    result.Status = validationResult.Status;
                    result.ErrorMessage = validationResult.ErrorMessage;
                    result.ValidationDetails = validationResult.Details;
                    results.Add(result);
                    continue;
                }

                var attendance = await CreateAttendanceFromUpload(upload, ct);
                _context.Attendances.Add(attendance);

                result.Status = SyncResultStatus.Success;
                result.ServerId = attendance.AttendanceId;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error processing upload {ClientGeneratedId}", upload.ClientGeneratedId);
                result.Status = SyncResultStatus.ServerError;
                result.ErrorMessage = "Internal server error";
            }

            results.Add(result);
        }

        if (results.Any(r => r.Status == SyncResultStatus.Success))
        {
            await _context.SaveChangesAsync(ct);

            // Update daily summaries for all successfully synced attendances
            var successfulUploads = uploads
                .Where((u, i) => results[i].Status == SyncResultStatus.Success)
                .ToList();

            // Determine WorkDate for each upload — for night shifts, a post-midnight
            // timestamp maps to the previous day's WorkDate
            var personDates = new List<(Guid PersonId, DateOnly WorkDate)>();
            foreach (var u in successfulUploads)
            {
                var wd = await DetermineWorkDateForUploadAsync(u, ct);
                if (!personDates.Contains((u.PersonId, wd)))
                    personDates.Add((u.PersonId, wd));
            }

            foreach (var (personId, workDate) in personDates)
            {
                try
                {
                    await _dailyAttendanceService.UpdateDailySummaryAsync(personId, workDate, ct);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Failed to update daily summary for PersonId {PersonId} on {Date}",
                        personId, workDate);
                }
            }
        }

        return results;
    }

    private async Task<(List<AttendanceDownloadDto> NewAttendances,
                       List<AttendanceDownloadDto> UpdatedAttendances,
                       List<Guid> DeletedAttendanceIds)> GetOptimizedDownloadData(
        Guid personId,
        DateTime lastSyncTimestamp,
        CancellationToken ct)
    {
        var baseQuery = _context.Attendances
            .Where(a => a.PersonaId == personId);

        var newAttendances = await baseQuery
            .Where(a => a.Created > lastSyncTimestamp && a.DeletedAt == null)
            .Select(a => MapToDownloadDto(a))
            .ToListAsync(ct);

        var updatedAttendances = await baseQuery
            .Where(a => a.Created <= lastSyncTimestamp &&
                       a.LastModified > lastSyncTimestamp &&
                       a.DeletedAt == null)
            .Select(a => MapToDownloadDto(a))
            .ToListAsync(ct);

        var deletedIds = await baseQuery
            .Where(a => a.DeletedAt > lastSyncTimestamp)
            .Select(a => a.AttendanceId)
            .ToListAsync(ct);

        return (newAttendances, updatedAttendances, deletedIds);
    }

    private ValidationResult ValidateUpload(AttendanceUploadDto upload)
    {
        var result = new ValidationResult { IsValid = true };

        var now = DateTime.UtcNow;
        if (upload.Timestamp > now.AddMinutes(5))
        {
            return new ValidationResult
            {
                IsValid = false,
                Status = SyncResultStatus.TimestampInvalid,
                ErrorMessage = "Timestamp is too far in the future",
                Details = new Dictionary<string, object> { ["MaxAllowed"] = now.AddMinutes(5) }
            };
        }

        if (upload.Timestamp < now.AddDays(-30))
        {
            return new ValidationResult
            {
                IsValid = false,
                Status = SyncResultStatus.TimestampInvalid,
                ErrorMessage = "Timestamp is too old",
                Details = new Dictionary<string, object> { ["MinAllowed"] = now.AddDays(-30) }
            };
        }

        if (Math.Abs(upload.GeoLat) > 90 || Math.Abs(upload.GeoLng) > 180)
        {
            return new ValidationResult
            {
                IsValid = false,
                Status = SyncResultStatus.GeolocationInvalid,
                ErrorMessage = "Invalid coordinates",
                Details = new Dictionary<string, object>
                {
                    ["Latitude"] = upload.GeoLat,
                    ["Longitude"] = upload.GeoLng
                }
            };
        }

        return result;
    }

    private async Task<Attendance> CreateAttendanceFromUpload(
        AttendanceUploadDto upload,
        CancellationToken ct)
    {
        var person = await _context.Personas.FindAsync(upload.PersonId);

        // Validate against schedule.
        //
        // Hora LOCAL de la empresa: el turno se define en local y la marca llega en UTC.
        // Ver Domain/Helpers/HoraLocalDelTenant.cs.
        var horaLocal = await HoraLocalDeLaEmpresaAsync(upload, person?.TenantId, ct);
        var scheduleValidation = await ValidateAgainstScheduleAsync(upload, person?.GroupId, horaLocal, ct);

        // Validate geolocation server-side
        var geoResult = await _validationService.ValidateGeolocationAsync(
            person!.TenantId!.Value,
            person.GroupId!.Value,
            upload.GeoLat,
            upload.GeoLng,
            upload.GeoAccuracy,
            ct);

        var attendance = new Attendance
        {
            AttendanceId = Guid.NewGuid(),
            ClientGeneratedId = upload.ClientGeneratedId,
            TenantId = person.TenantId!.Value,
            PersonaId = upload.PersonId,
            GroupId = person.GroupId!.Value,
            MarkedByPersonaId = person.PersonaId,
            PhysicalDeviceId = upload.PhysicalDeviceId,
            AttendanceType = upload.AttendanceType,
            Timestamp = upload.Timestamp,
            GeoLat = upload.GeoLat,
            GeoLng = upload.GeoLng,
            // Acotados aca y no en el validador porque el write del /sync es un unico
            // SaveChanges para TODO el lote: una sola fila pasada de rango se lleva
            // tambien las marcas buenas, y el movil reintenta para siempre. Ver GeoAcotado.
            GeoAccuracy = GeoAcotado.Precision(upload.GeoAccuracy),
            IsGeoValid = geoResult.IsGeoValid,
            // Idem: viene del celular, no se verifico aca.
            BiometricConfidence = null,
            BiometricPassed = null,
            AuthenticationMethod = upload.AuthenticationMethod,
            SyncedAt = DateTime.UtcNow,
            ModeId = 1,
            GeoRadiusUsed = geoResult.GeoRadiusUsed,
            GeoDistanceMeters = GeoAcotado.Distancia(geoResult.GeoDistanceMeters),
            LocationId = geoResult.LocationId,
            BiometricThresholdUsed = null
        };

        // Set status based on schedule validation
        if (scheduleValidation.IsWithinSchedule)
        {
            attendance.Status = AttendanceStatus.Synced;
            attendance.RequiresApproval = false;
        }
        else
        {
            attendance.Status = AttendanceStatus.PendingApproval;
            attendance.RequiresApproval = true;
            attendance.ApprovalReason = scheduleValidation.Reason;
            _logger.LogInformation(
                "Attendance marked outside schedule for PersonaId {PersonaId}: {Reason}",
                upload.PersonId, scheduleValidation.Reason);
        }

        // Merge geo approval
        if (geoResult.RequiresApproval)
        {
            attendance.RequiresApproval = true;
            attendance.Status = AttendanceStatus.PendingApproval;
            attendance.ApprovalReason = string.IsNullOrEmpty(attendance.ApprovalReason)
                ? geoResult.ApprovalReason
                : $"{attendance.ApprovalReason} | {geoResult.ApprovalReason}";
        }

        return attendance;
    }

    // Resto de métodos sin cambios...
    private static AttendanceDownloadDto MapToDownloadDto(Attendance attendance)
    {
        return new AttendanceDownloadDto
        {
            AttendanceId = attendance.AttendanceId,
            PersonId = attendance.PersonaId,
            AttendanceType = attendance.AttendanceType,
            Timestamp = attendance.Timestamp,
            Status = attendance.Status,
            GeoLat = attendance.GeoLat,
            GeoLng = attendance.GeoLng,
            IsGeoValid = attendance.IsGeoValid,
            BiometricPassed = attendance.BiometricPassed,
            DeletedAt = attendance.DeletedAt,
            LastModified = attendance.LastModified.DateTime,
            ValidationMessage = attendance.Status == AttendanceStatus.Flagged ? "Requires validation" : null
        };
    }

    private static SyncMetricsDto CalculateMetrics(AttendanceSyncResponse response)
    {
        var uploads = response.UploadResults;
        return new SyncMetricsDto
        {
            TotalUploaded = uploads.Count,
            SuccessfulUploads = uploads.Count(r => r.Status == SyncResultStatus.Success),
            FailedUploads = uploads.Count(r => r.Status != SyncResultStatus.Success && r.Status != SyncResultStatus.Duplicate),
            DuplicateUploads = uploads.Count(r => r.Status == SyncResultStatus.Duplicate),
            NewDownloaded = response.NewAttendances.Count,
            UpdatedDownloaded = response.UpdatedAttendances.Count,
            DeletedDownloaded = response.DeletedAttendanceIds.Count
        };
    }

    private class ValidationResult
    {
        public bool IsValid { get; set; }
        public SyncResultStatus Status { get; set; }
        public string ErrorMessage { get; set; } = string.Empty;
        public Dictionary<string, object>? Details { get; set; }
    }

    private class ScheduleValidationResult
    {
        public bool IsWithinSchedule { get; set; }
        public string? Reason { get; set; }
    }

    /// <summary>
    /// Pasa el timestamp UTC de la marca a la hora local de la empresa, que es la unica contra
    /// la que tiene sentido comparar un turno. Si la zona no se reconoce cae a UTC y avisa.
    /// </summary>
    private async Task<DateTime> HoraLocalDeLaEmpresaAsync(
        AttendanceUploadDto upload, Guid? tenantId, CancellationToken ct)
    {
        var timezone = tenantId is null
            ? null
            : await _context.Tenants
                .Where(t => t.TenantId == tenantId.Value)
                .Select(t => t.Timezone)
                .FirstOrDefaultAsync(ct);

        var local = HoraLocalDelTenant.Convertir(upload.Timestamp, timezone, out var zonaValida);

        if (!zonaValida)
        {
            _logger.LogWarning(
                "Persona {PersonaId}: la zona horaria '{Timezone}' de su empresa no se reconoce; " +
                "se compara contra el turno en UTC",
                upload.PersonId, timezone ?? "(vacía)");
        }

        return local;
    }

    private async Task<ScheduleValidationResult> ValidateAgainstScheduleAsync(
        AttendanceUploadDto upload,
        Guid? groupId,
        DateTime horaLocal,
        CancellationToken ct)
    {
        var time = TimeOnly.FromDateTime(horaLocal);

        // Try today's assignments first
        var todayResult = await TryValidateForDate(upload, groupId, DateOnly.FromDateTime(horaLocal), horaLocal, ct);
        if (todayResult != null)
            return todayResult;

        // If early morning and no assignment, check previous day for night shift
        if (time.Hour < 12)
        {
            var prevDate = DateOnly.FromDateTime(horaLocal).AddDays(-1);
            var prevResult = await TryValidateForDate(upload, groupId, prevDate, horaLocal, ct);
            if (prevResult != null)
                return prevResult;
        }

        // No schedule assigned for this day
        var dayName = GetDayName((int)horaLocal.DayOfWeek);
        return new ScheduleValidationResult
        {
            IsWithinSchedule = false,
            Reason = $"Sin turno asignado para {dayName}"
        };
    }

    private async Task<ScheduleValidationResult?> TryValidateForDate(
        AttendanceUploadDto upload, Guid? groupId, DateOnly date, DateTime horaLocal, CancellationToken ct)
    {
        // El domingo .NET lo numera 0 y la columna guarda 7, asi que el cast crudo no
        // matcheaba ninguna fila y la marca del domingo quedaba "sin turno asignado".
        var diaDeTrabajo = DiaDeTrabajo.De(date);

        var individualAssignment = await _context.ScheduleAssignments
            .Include(sa => sa.ShiftTemplate)
            .FirstOrDefaultAsync(sa =>
                sa.PersonaId == upload.PersonId &&
                sa.DayOfWeek == diaDeTrabajo &&
                sa.IsActive, ct);

        if (individualAssignment?.ShiftTemplate != null)
            return ValidateTimeAgainstShift(horaLocal, individualAssignment.ShiftTemplate);

        if (groupId.HasValue)
        {
            var groupAssignment = await _context.ScheduleAssignments
                .Include(sa => sa.ShiftTemplate)
                .FirstOrDefaultAsync(sa =>
                    sa.GroupId == groupId &&
                    sa.PersonaId == null &&
                    sa.DayOfWeek == diaDeTrabajo &&
                    sa.IsActive, ct);

            if (groupAssignment?.ShiftTemplate != null)
                return ValidateTimeAgainstShift(horaLocal, groupAssignment.ShiftTemplate);
        }

        return null; // No assignment found for this date
    }

    private static ScheduleValidationResult ValidateTimeAgainstShift(
        DateTime horaLocal,
        ShiftTemplate shift)
    {
        var time = TimeOnly.FromDateTime(horaLocal);
        var toleranceMinutes = 120; // 2h tolerance for sync uploads

        if (ShiftTimeHelper.IsTimeWithinShiftWithTolerance(
            time, shift.StartTime, shift.EndTime, toleranceMinutes))
        {
            return new ScheduleValidationResult { IsWithinSchedule = true };
        }

        return new ScheduleValidationResult
        {
            IsWithinSchedule = false,
            Reason = $"Fuera de horario ({shift.Name}: {shift.StartTime:HH\\:mm}-{shift.EndTime:HH\\:mm}, marcó {time:HH\\:mm})"
        };
    }

    /// <summary>
    /// Determines WorkDate for an upload, checking previous day for night shifts.
    /// </summary>
    private async Task<DateOnly> DetermineWorkDateForUploadAsync(
        AttendanceUploadDto upload, CancellationToken ct)
    {
        var person0 = await _context.Personas
            .Where(p => p.PersonaId == upload.PersonId)
            .Select(p => new { p.TenantId })
            .FirstOrDefaultAsync(ct);
        var horaLocal = await HoraLocalDeLaEmpresaAsync(upload, person0?.TenantId, ct);

        var date = DateOnly.FromDateTime(horaLocal);
        var time = TimeOnly.FromDateTime(horaLocal);

        // If early morning, check previous day's night shift
        if (time.Hour < 12)
        {
            var prevDate = date.AddDays(-1);
            var person = await _context.Personas.FindAsync(upload.PersonId);

            if (person?.GroupId != null)
            {
                // Mismo bug para el dia anterior: el turno nocturno del domingo que
                // termina el lunes a la madrugada no se detectaba.
                var diaAnterior = DiaDeTrabajo.De(prevDate);
                var assignment = await _context.ScheduleAssignments
                    .Include(sa => sa.ShiftTemplate)
                    .FirstOrDefaultAsync(sa =>
                        (sa.PersonaId == upload.PersonId ||
                         (sa.PersonaId == null && sa.GroupId == person.GroupId)) &&
                        sa.DayOfWeek == diaAnterior &&
                        sa.IsActive, ct);

                if (assignment?.ShiftTemplate != null &&
                    ShiftTimeHelper.CrossesMidnight(assignment.ShiftTemplate.StartTime, assignment.ShiftTemplate.EndTime))
                {
                    return ShiftTimeHelper.DetermineWorkDate(
                        upload.Timestamp, assignment.ShiftTemplate.StartTime, assignment.ShiftTemplate.EndTime);
                }
            }
        }

        return date;
    }

    private static string GetDayName(int dayOfWeek)
    {
        return dayOfWeek switch
        {
            0 => "Domingo",
            1 => "Lunes",
            2 => "Martes",
            3 => "Miércoles",
            4 => "Jueves",
            5 => "Viernes",
            6 => "Sábado",
            _ => "Día desconocido"
        };
    }

    private async Task<List<ApprovalNotificationDto>> GetApprovalNotificationsAsync(
        Guid personId,
        DateTime lastSyncTimestamp,
        CancellationToken ct)
    {
        // Get attendances that were approved or rejected since last sync
        var notifications = await _context.Attendances
            .Include(a => a.ApprovedByPersona)
            .Where(a => a.PersonaId == personId &&
                       (a.Status == AttendanceStatus.Approved || a.Status == AttendanceStatus.Rejected) &&
                       a.ApprovedAt > lastSyncTimestamp)
            .Select(a => new ApprovalNotificationDto
            {
                AttendanceId = a.AttendanceId,
                Status = (int)a.Status,
                StatusName = a.Status == AttendanceStatus.Approved ? "Aprobada" : "Rechazada",
                Timestamp = a.Timestamp,
                AttendanceType = (int)a.AttendanceType,
                ApprovalNotes = a.ApprovalNotes,
                ApprovedAt = a.ApprovedAt,
                ApprovedByName = a.ApprovedByPersona != null
                    ? $"{a.ApprovedByPersona.FirstName} {a.ApprovedByPersona.LastName}"
                    : null
            })
            .ToListAsync(ct);

        return notifications;
    }

    private async Task<(List<MyScheduleAssignmentDto> Assignments, bool HasChanges)> GetScheduleAssignmentsAsync(
        Guid personId,
        CancellationToken ct)
    {
        var person = await _context.Personas.FindAsync(personId);
        if (person == null)
        {
            return (new List<MyScheduleAssignmentDto>(), false);
        }

        var groupId = person.GroupId;

        // Get individual assignments
        var individualAssignments = await _context.ScheduleAssignments
            .Include(sa => sa.ShiftTemplate)
            .Where(sa => sa.PersonaId == personId && sa.IsActive)
            .ToListAsync(ct);

        // Get group assignments (if no individual for that day)
        var groupAssignments = groupId.HasValue
            ? await _context.ScheduleAssignments
                .Include(sa => sa.ShiftTemplate)
                .Where(sa => sa.GroupId == groupId && sa.PersonaId == null && sa.IsActive)
                .ToListAsync(ct)
            : new List<ScheduleAssignment>();

        var assignments = new List<MyScheduleAssignmentDto>();
        var individualDays = individualAssignments.Select(a => (int)a.DayOfWeek).ToHashSet();

        // Add individual assignments
        foreach (var sa in individualAssignments.Where(sa => sa.ShiftTemplate != null))
        {
            assignments.Add(new MyScheduleAssignmentDto
            {
                DayOfWeek = (int)sa.DayOfWeek,
                ShiftName = sa.ShiftTemplate!.Name,
                ShiftCode = sa.ShiftTemplate.Code,
                StartTime = sa.ShiftTemplate.StartTime.ToTimeSpan(),
                EndTime = sa.ShiftTemplate.EndTime.ToTimeSpan(),
                Color = sa.ShiftTemplate.Color ?? "#4CAF50",
                IsGroupLevel = false,
                ShiftTemplateId = sa.ShiftTemplateId
            });
        }

        // Add group assignments (only for days without individual)
        foreach (var sa in groupAssignments.Where(sa => sa.ShiftTemplate != null))
        {
            if (!individualDays.Contains((int)sa.DayOfWeek))
            {
                assignments.Add(new MyScheduleAssignmentDto
                {
                    DayOfWeek = (int)sa.DayOfWeek,
                    ShiftName = sa.ShiftTemplate!.Name,
                    ShiftCode = sa.ShiftTemplate.Code,
                    StartTime = sa.ShiftTemplate.StartTime.ToTimeSpan(),
                    EndTime = sa.ShiftTemplate.EndTime.ToTimeSpan(),
                    Color = sa.ShiftTemplate.Color ?? "#4CAF50",
                    IsGroupLevel = true,
                    ShiftTemplateId = sa.ShiftTemplateId
                });
            }
        }

        // TODO: Track schedule changes with a LastModified timestamp
        // For now, always return assignments (mobile can compare locally)
        return (assignments, true);
    }
}
