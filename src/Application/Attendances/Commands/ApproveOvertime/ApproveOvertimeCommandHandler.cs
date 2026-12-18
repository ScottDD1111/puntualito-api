using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Common.Seguridad;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Application.Attendances.Commands.ApproveOvertime;

public class ApproveOvertimeCommandHandler :
    IRequestHandler<ApproveOvertimeCommand, ApproveOvertimeResult>,
    IRequestHandler<RejectOvertimeCommand, ApproveOvertimeResult>
{
    private readonly IApplicationDbContext _context;
    private readonly IUser _currentUser;
    private readonly IRolePermissionService _permissionService;

    private readonly ITenantContextService _tenantContext;

    public ApproveOvertimeCommandHandler(
        IApplicationDbContext context,
        IUser currentUser,
        IRolePermissionService permissionService,
        ITenantContextService tenantContext)
    {
        _context = context;
        _currentUser = currentUser;
        _permissionService = permissionService;
        _tenantContext = tenantContext;
    }

    public async Task<ApproveOvertimeResult> Handle(
        ApproveOvertimeCommand request, CancellationToken cancellationToken)
    {
        var (approverGuid, error) = ValidateCurrentUser();
        if (error != null) return error;

        // Las horas extra aprobadas son plata. Sin acotar por empresa, el ADMIN de una podia
        // aprobar —con los minutos que quisiera, el body no tiene tope— las de otra.
        var alcance = await AlcanceDeEmpresa.DeQuienPreguntaAsync(_currentUser, _tenantContext, _permissionService);

        var summary = await _context.DailyAttendanceSummaries
            .FirstOrDefaultAsync(
                d => d.DailyAttendanceSummaryId == request.SummaryId
                     && (alcance == null || d.TenantId == alcance),
                cancellationToken);

        if (summary == null)
            return ApproveOvertimeResult.Failure("Resumen diario no encontrado");

        if (!summary.HasPendingOvertimeApproval)
            return ApproveOvertimeResult.Failure("Este resumen no tiene overtime pendiente de aprobación");

        if (!await CanApproveAsync(approverGuid, summary.TenantId, cancellationToken))
            return ApproveOvertimeResult.Failure("No tienes permiso para aprobar overtime");

        // Use supervisor-adjusted minutes if provided, otherwise use payable
        summary.MinutesOvertimeApproved = request.ApprovedMinutes ?? summary.MinutesOvertimePayable;
        summary.OvertimeApproved = true;
        summary.HasPendingOvertimeApproval = false;
        summary.OvertimeApprovedByPersonaId = approverGuid;
        summary.OvertimeApprovedAt = DateTime.UtcNow;
        summary.OvertimeApprovalNotes = request.Notes;
        summary.LastModifiedBy = _currentUser.PersonaId;
        summary.MinutesWorked = summary.MinutesRegular + summary.MinutesOvertimeApproved;

        await _context.SaveChangesAsync(cancellationToken);
        return ApproveOvertimeResult.Success(summary.DailyAttendanceSummaryId);
    }

    public async Task<ApproveOvertimeResult> Handle(
        RejectOvertimeCommand request, CancellationToken cancellationToken)
    {
        var (approverGuid, error) = ValidateCurrentUser();
        if (error != null) return error;

        // Las horas extra aprobadas son plata. Sin acotar por empresa, el ADMIN de una podia
        // aprobar —con los minutos que quisiera, el body no tiene tope— las de otra.
        var alcance = await AlcanceDeEmpresa.DeQuienPreguntaAsync(_currentUser, _tenantContext, _permissionService);

        var summary = await _context.DailyAttendanceSummaries
            .FirstOrDefaultAsync(
                d => d.DailyAttendanceSummaryId == request.SummaryId
                     && (alcance == null || d.TenantId == alcance),
                cancellationToken);

        if (summary == null)
            return ApproveOvertimeResult.Failure("Resumen diario no encontrado");

        if (!summary.HasPendingOvertimeApproval)
            return ApproveOvertimeResult.Failure("Este resumen no tiene overtime pendiente de aprobación");

        if (!await CanApproveAsync(approverGuid, summary.TenantId, cancellationToken))
            return ApproveOvertimeResult.Failure("No tienes permiso para rechazar overtime");

        summary.OvertimeApproved = false;
        summary.HasPendingOvertimeApproval = false;
        summary.OvertimeApprovedByPersonaId = approverGuid;
        summary.OvertimeApprovedAt = DateTime.UtcNow;
        summary.OvertimeApprovalNotes = request.Reason;
        summary.LastModifiedBy = _currentUser.PersonaId;
        summary.MinutesOvertimeApproved = 0;

        // MinutesWorked stays as MinutesRegular only (no overtime)

        await _context.SaveChangesAsync(cancellationToken);
        return ApproveOvertimeResult.Success(summary.DailyAttendanceSummaryId);
    }

    private (Guid approverGuid, ApproveOvertimeResult? error) ValidateCurrentUser()
    {
        var currentUserId = _currentUser.PersonaId;
        if (string.IsNullOrEmpty(currentUserId) || !Guid.TryParse(currentUserId, out var approverGuid))
            return (Guid.Empty, ApproveOvertimeResult.Failure("Usuario no autenticado"));
        return (approverGuid, null);
    }

    private async Task<bool> CanApproveAsync(Guid approverId, Guid tenantId, CancellationToken ct)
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

        return roleKeys.Contains("SUPER_ADMIN") ||
               roleKeys.Contains("ADMIN") ||
               roleKeys.Contains("DIRECTOR");
    }
}
