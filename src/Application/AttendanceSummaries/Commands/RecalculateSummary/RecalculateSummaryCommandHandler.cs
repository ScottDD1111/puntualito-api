using CleanArchitecture.Application.Common.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Application.AttendanceSummaries.Commands.RecalculateSummary;

public class RecalculateSummaryCommandHandler : IRequestHandler<RecalculateSummaryCommand, RecalculateSummaryResult>
{
    private readonly IApplicationDbContext _context;
    private readonly IUser _currentUserService;
    private readonly IDailyAttendanceService _attendanceService;
    private readonly IAppLogger _logger;
    private readonly IRolePermissionService _permissionService;

    public RecalculateSummaryCommandHandler(
        IApplicationDbContext context,
        IUser currentUserService,
        IDailyAttendanceService attendanceService,
        IAppLogger logger,
        IRolePermissionService permissionService)
    {
        _context = context;
        _currentUserService = currentUserService;
        _attendanceService = attendanceService;
        _logger = logger;
        _permissionService = permissionService;
    }

    public async Task<RecalculateSummaryResult> Handle(RecalculateSummaryCommand request, CancellationToken cancellationToken)
    {
        try
        {
            _logger.LogInformation("Recalculating attendance summary for persona {PersonaId}",
                typeof(RecalculateSummaryCommandHandler), request.PersonaId);

            // 1. Validate authentication
            var currentUserId = _currentUserService.PersonaId;
            if (string.IsNullOrEmpty(currentUserId) || !Guid.TryParse(currentUserId, out var currentUserGuid))
            {
                return RecalculateSummaryResult.Failure("Usuario no autenticado");
            }

            var currentPersona = await _context.Personas
                .FirstOrDefaultAsync(p => p.PersonaId == currentUserGuid, cancellationToken);

            if (currentPersona == null)
            {
                return RecalculateSummaryResult.Failure("Usuario actual no encontrado");
            }

            // 2. Validate permissions: Only ADMIN, SUPER_ADMIN, DIRECTOR, or LEADER can recalculate
            var userRoles = await _permissionService.GetUserActiveRolesAsync(currentUserGuid);
            var canRecalculate = userRoles.Contains("ADMIN") ||
                                 userRoles.Contains("SUPER_ADMIN") ||
                                 userRoles.Contains("DIRECTOR") ||
                                 userRoles.Contains("LEADER");

            if (!canRecalculate)
            {
                return RecalculateSummaryResult.Failure("No tiene permisos para recalcular resúmenes de asistencia");
            }

            // 3. Validate target persona exists
            var targetPersona = await _context.Personas
                .FirstOrDefaultAsync(p => p.PersonaId == request.PersonaId && !p.Archived, cancellationToken);

            if (targetPersona == null)
            {
                return RecalculateSummaryResult.Failure("La persona especificada no existe");
            }

            // 4. Validate tenant access
            if (currentPersona.TenantId != null && targetPersona.TenantId != currentPersona.TenantId)
            {
                return RecalculateSummaryResult.Failure("No tiene acceso a esta persona");
            }

            // 5. For LEADER/DIRECTOR, validate they have access to the persona's group
            if (userRoles.Contains("LEADER") || userRoles.Contains("DIRECTOR"))
            {
                if (!userRoles.Contains("ADMIN") && !userRoles.Contains("SUPER_ADMIN"))
                {
                    var currentUserGroups = await _context.Groups
                        .Where(g => (g.LeaderPersonaId == currentUserGuid || g.DirectorPersonaId == currentUserGuid) && !g.Archived)
                        .Select(g => g.GroupId)
                        .ToListAsync(cancellationToken);

                    var personaInUserGroups = targetPersona.GroupId.HasValue &&
                                              currentUserGroups.Contains(targetPersona.GroupId.Value);

                    if (!personaInUserGroups)
                    {
                        return RecalculateSummaryResult.Failure("No tiene acceso a esta persona");
                    }
                }
            }

            // 6. Determine work date
            var workDate = request.Date ?? DateOnly.FromDateTime(DateTime.Today);

            // 7. Recalculate summary
            var summary = await _attendanceService.RecalculateSummaryAsync(request.PersonaId, workDate, cancellationToken);

            _logger.LogInformation("Recalculated attendance summary for persona {PersonaId} on {Date}",
                typeof(RecalculateSummaryCommandHandler), request.PersonaId, workDate);

            // 8. Map to DTO
            var shiftName = summary.ResolvedShiftTemplateId.HasValue
                ? await _context.ShiftTemplates
                    .Where(s => s.ShiftTemplateId == summary.ResolvedShiftTemplateId.Value)
                    .Select(s => s.Name)
                    .FirstOrDefaultAsync(cancellationToken)
                : null;

            var personaName = $"{targetPersona.FirstName} {targetPersona.LastName}".Trim();

            var dto = new AttendanceSummaryDto
            {
                DailyAttendanceSummaryId = summary.DailyAttendanceSummaryId,
                TenantId = summary.TenantId,
                PersonId = summary.PersonaId,
                PersonName = personaName,
                DocumentNumber = targetPersona.DocumentNumber,
                EmployeeNumber = targetPersona.EmployeeNumber,
                WorkDate = summary.WorkDate,
                IsScheduledToWork = summary.IsScheduledToWork,
                ShiftName = shiftName,
                ExpectedStartTime = summary.ExpectedStartTime,
                ExpectedEndTime = summary.ExpectedEndTime,
                ActualStartTime = summary.ActualStartTime,
                ActualEndTime = summary.ActualEndTime,
                SnappedStartTime = summary.SnappedStartTime,
                SnappedEndTime = summary.SnappedEndTime,
                MinutesWorked = summary.MinutesWorked,
                MinutesRegular = summary.MinutesRegular,
                MinutesOvertimePre = summary.MinutesOvertimePre,
                MinutesOvertimePost = summary.MinutesOvertimePost,
                MinutesLate = summary.MinutesLate,
                MinutesEarly = summary.MinutesEarly,
                MinutesOvertime = summary.MinutesOvertime,
                MinutesOvertimePayable = summary.MinutesOvertimePayable,
                MinutesOvertimeApproved = summary.MinutesOvertimeApproved,
                IsCheckOutMissing = summary.IsCheckOutMissing,
                WasAbsent = summary.WasAbsent,
                WasOnTime = summary.WasOnTime,
                WasLate = summary.WasLate,
                WasExcused = summary.WasExcused,
                HasPendingOvertimeApproval = summary.HasPendingOvertimeApproval,
                OvertimeBelowMinimumThreshold = summary.OvertimeBelowMinimumThreshold,
                OvertimeApproved = summary.OvertimeApproved,
                OvertimeApprovedByPersonaId = summary.OvertimeApprovedByPersonaId,
                OvertimeApprovedAt = summary.OvertimeApprovedAt,
                OvertimeApprovalNotes = summary.OvertimeApprovalNotes,
                ResolutionSource = summary.ResolutionSource
            };

            return RecalculateSummaryResult.Success(dto);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error recalculating attendance summary for persona {PersonaId}",
                typeof(RecalculateSummaryCommandHandler), request.PersonaId);
            return RecalculateSummaryResult.Failure("Error interno del sistema al recalcular resumen de asistencia");
        }
    }
}
