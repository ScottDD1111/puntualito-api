using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Common.Seguridad;
using CleanArchitecture.Domain.Enums;
using CleanArchitecture.Domain.Helpers;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Application.Attendances.Commands.ApproveAttendance;

public class ApproveAttendanceCommandHandler :
    IRequestHandler<ApproveAttendanceCommand, ApproveAttendanceResult>,
    IRequestHandler<BulkApproveAttendanceCommand, BulkApproveAttendanceResult>
{
    private readonly IApplicationDbContext _context;
    private readonly IUser _currentUser;
    private readonly IRolePermissionService _permissionService;
    private readonly IDailyAttendanceService _dailyAttendanceService;
    private readonly ITenantContextService _tenantContext;

    public ApproveAttendanceCommandHandler(
        IApplicationDbContext context,
        IUser currentUser,
        IRolePermissionService permissionService,
        IDailyAttendanceService dailyAttendanceService,
        ITenantContextService tenantContext)
    {
        _context = context;
        _currentUser = currentUser;
        _permissionService = permissionService;
        _dailyAttendanceService = dailyAttendanceService;
        _tenantContext = tenantContext;
    }

    public async Task<ApproveAttendanceResult> Handle(
        ApproveAttendanceCommand request,
        CancellationToken cancellationToken)
    {
        var currentUserId = _currentUser.PersonaId;
        if (string.IsNullOrEmpty(currentUserId) || !Guid.TryParse(currentUserId, out var approverGuid))
        {
            return ApproveAttendanceResult.Failure("Usuario no autenticado");
        }

        // Aprobar es ESCRIBIR. Sin acotar por empresa, el ADMIN de una podia aprobar —o
        // rechazar— marcas de otra, firmandolas con su propio id.
        // Ver Application/Common/Seguridad/AlcanceDeEmpresa.cs.
        var alcance = await AlcanceDeEmpresa.DeQuienPreguntaAsync(
            _currentUser, _tenantContext, _permissionService);

        var attendance = await _context.Attendances
            .Include(a => a.Group)
            .FirstOrDefaultAsync(
                a => a.AttendanceId == request.AttendanceId
                     && (alcance == null || a.TenantId == alcance),
                cancellationToken);

        if (attendance == null)
        {
            return ApproveAttendanceResult.Failure("Asistencia no encontrada");
        }

        if (attendance.Status != AttendanceStatus.PendingApproval)
        {
            return ApproveAttendanceResult.Failure("Esta asistencia no requiere aprobación");
        }

        // Verify permission to approve
        var canApprove = await CanApproveAsync(approverGuid, attendance.GroupId, cancellationToken);
        if (!canApprove)
        {
            return ApproveAttendanceResult.Failure("No tienes permiso para aprobar esta asistencia");
        }

        // Approve the attendance
        attendance.Status = AttendanceStatus.Approved;
        attendance.RequiresApproval = false;
        attendance.ApprovedByPersonaId = approverGuid;
        attendance.ApprovedAt = DateTime.UtcNow;
        attendance.ApprovalNotes = request.Notes;
        attendance.LastModifiedBy = currentUserId;

        await _context.SaveChangesAsync(cancellationToken);

        // Recalculate daily summary — resolve WorkDate correctly for night shifts
        var workDate = await ResolveWorkDateAsync(attendance.PersonaId, attendance.GroupId, attendance.TenantId, attendance.Timestamp, cancellationToken);
        var summary = await _dailyAttendanceService.UpdateDailySummaryAsync(attendance.PersonaId, workDate, cancellationToken);

        // Si la asistencia aprobada generó overtime, auto-aprobarlo
        // (el supervisor ya validó esta marcación, el overtime resultante es legítimo)
        if (summary.HasPendingOvertimeApproval && summary.MinutesOvertime > 0)
        {
            summary.OvertimeApproved = true;
            summary.HasPendingOvertimeApproval = false;
            summary.OvertimeApprovedByPersonaId = approverGuid;
            summary.OvertimeApprovedAt = DateTime.UtcNow;
            summary.OvertimeApprovalNotes = "Auto-aprobado con aprobación de asistencia";
            summary.MinutesWorked = summary.MinutesRegular + summary.MinutesOvertime;
            await _context.SaveChangesAsync(cancellationToken);
        }

        return ApproveAttendanceResult.Success(attendance.AttendanceId);
    }

    public async Task<BulkApproveAttendanceResult> Handle(
        BulkApproveAttendanceCommand request,
        CancellationToken cancellationToken)
    {
        var currentUserId = _currentUser.PersonaId;
        if (string.IsNullOrEmpty(currentUserId) || !Guid.TryParse(currentUserId, out var approverGuid))
        {
            return new BulkApproveAttendanceResult
            {
                IsSuccess = false,
                Message = "Usuario no autenticado"
            };
        }

        var result = new BulkApproveAttendanceResult();

        // En lote es peor: el body puede mezclar ids de varias empresas en una sola llamada.
        // Las ajenas quedan fuera del Where y se reportan como no encontradas.
        var alcanceLote = await AlcanceDeEmpresa.DeQuienPreguntaAsync(
            _currentUser, _tenantContext, _permissionService);

        var attendances = await _context.Attendances
            .Include(a => a.Group)
            .Where(a => request.AttendanceIds.Contains(a.AttendanceId)
                        && (alcanceLote == null || a.TenantId == alcanceLote))
            .ToListAsync(cancellationToken);

        foreach (var attendance in attendances)
        {
            if (attendance.Status != AttendanceStatus.PendingApproval)
            {
                result.Errors.Add($"Asistencia {attendance.AttendanceId}: no requiere aprobación");
                result.FailedCount++;
                continue;
            }

            var canApprove = await CanApproveAsync(approverGuid, attendance.GroupId, cancellationToken);
            if (!canApprove)
            {
                result.Errors.Add($"Asistencia {attendance.AttendanceId}: sin permiso para aprobar");
                result.FailedCount++;
                continue;
            }

            attendance.Status = AttendanceStatus.Approved;
            attendance.RequiresApproval = false;
            attendance.ApprovedByPersonaId = approverGuid;
            attendance.ApprovedAt = DateTime.UtcNow;
            attendance.ApprovalNotes = request.Notes;
            attendance.LastModifiedBy = currentUserId;

            result.ApprovedIds.Add(attendance.AttendanceId);
            result.ApprovedCount++;
        }

        if (result.ApprovedCount > 0)
        {
            await _context.SaveChangesAsync(cancellationToken);

            // Recalculate daily summaries for all approved attendances
            var approvedAttendances = attendances.Where(a => result.ApprovedIds.Contains(a.AttendanceId));
            foreach (var attendance in approvedAttendances)
            {
                var workDate = await ResolveWorkDateAsync(attendance.PersonaId, attendance.GroupId, attendance.TenantId, attendance.Timestamp, cancellationToken);
                var summary = await _dailyAttendanceService.UpdateDailySummaryAsync(attendance.PersonaId, workDate, cancellationToken);

                // Auto-aprobar overtime generado por asistencia aprobada
                if (summary.HasPendingOvertimeApproval && summary.MinutesOvertime > 0)
                {
                    summary.OvertimeApproved = true;
                    summary.HasPendingOvertimeApproval = false;
                    summary.OvertimeApprovedByPersonaId = approverGuid;
                    summary.OvertimeApprovedAt = DateTime.UtcNow;
                    summary.OvertimeApprovalNotes = "Auto-aprobado con aprobación de asistencia";
                    summary.MinutesWorked = summary.MinutesRegular + summary.MinutesOvertime;
                }
            }
            await _context.SaveChangesAsync(cancellationToken);
        }

        result.IsSuccess = result.ApprovedCount > 0;
        result.Message = $"Aprobadas: {result.ApprovedCount}, Fallidas: {result.FailedCount}";

        return result;
    }

    /// <summary>
    /// La fecha de trabajo sale de la hora LOCAL de la empresa, no del UTC guardado.
    ///
    /// Si se resolviera sobre UTC, aprobar a mano una marca podria recalcular un WorkDate
    /// distinto del que uso la marca al registrarse —una marca del viernes 22:00 locales es
    /// sabado en UTC— y el resumen se imputaria a otro dia. Es el mismo error que habia en los
    /// tres caminos de marcaje. Ver Domain/Helpers/HoraLocalDelTenant.cs.
    /// </summary>
    private async Task<DateOnly> ResolveWorkDateAsync(
        Guid personaId, Guid groupId, Guid tenantId, DateTime timestamp, CancellationToken ct)
    {
        var timezone = await _context.Tenants
            .Where(t => t.TenantId == tenantId)
            .Select(t => t.Timezone)
            .FirstOrDefaultAsync(ct);

        var horaLocal = HoraLocalDelTenant.Convertir(timestamp, timezone, out _);

        var date = DateOnly.FromDateTime(horaLocal);
        var time = TimeOnly.FromDateTime(horaLocal);

        // If early morning, check if previous day had a night shift
        if (time.Hour < 12)
        {
            var prevDate = date.AddDays(-1);
            var prevDayOfWeek = DiaDeTrabajo.De(prevDate);

            var assignment = await _context.ScheduleAssignments
                .Include(sa => sa.ShiftTemplate)
                .Where(sa => (sa.PersonaId == personaId ||
                             (sa.PersonaId == null && sa.GroupId == groupId)) &&
                            sa.DayOfWeek == prevDayOfWeek &&
                            sa.IsActive)
                .OrderByDescending(sa => sa.PersonaId != null)
                .ThenByDescending(sa => sa.Priority)
                .FirstOrDefaultAsync(ct);

            if (assignment?.ShiftTemplate != null &&
                ShiftTimeHelper.CrossesMidnight(assignment.ShiftTemplate.StartTime, assignment.ShiftTemplate.EndTime))
            {
                return ShiftTimeHelper.DetermineWorkDate(
                    timestamp, assignment.ShiftTemplate.StartTime, assignment.ShiftTemplate.EndTime);
            }
        }

        return date;
    }

    private async Task<bool> CanApproveAsync(Guid approverId, Guid groupId, CancellationToken ct)
    {
        var approver = await _context.Personas
            .Include(p => p.PersonaRoles)
                .ThenInclude(pr => pr.Role)
            .FirstOrDefaultAsync(p => p.PersonaId == approverId, ct);

        if (approver == null) return false;

        var roleKeys = approver.PersonaRoles
            .Where(pr => pr.IsActive)
            .Select(pr => pr.Role?.RoleKey)
            .ToList();

        // Super Admin and Admin can approve anything
        if (roleKeys.Contains("SUPER_ADMIN") || roleKeys.Contains("ADMIN"))
        {
            return true;
        }

        // Director can approve only their groups
        if (roleKeys.Contains("DIRECTOR"))
        {
            var isDirectorOfGroup = await _context.Groups
                .AnyAsync(g => g.GroupId == groupId && g.DirectorPersonaId == approverId, ct);
            return isDirectorOfGroup;
        }

        return false;
    }
}
