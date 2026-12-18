using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Common.Seguridad;
using CleanArchitecture.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Application.Attendances.Commands.RejectAttendance;

public class RejectAttendanceCommandHandler : IRequestHandler<RejectAttendanceCommand, RejectAttendanceResult>
{
    private readonly IApplicationDbContext _context;
    private readonly IUser _currentUser;
    private readonly ITenantContextService _tenantContext;
    private readonly IRolePermissionService _roles;

    public RejectAttendanceCommandHandler(
        IApplicationDbContext context,
        IUser currentUser,
        ITenantContextService tenantContext,
        IRolePermissionService roles)
    {
        _context = context;
        _currentUser = currentUser;
        _tenantContext = tenantContext;
        _roles = roles;
    }

    public async Task<RejectAttendanceResult> Handle(
        RejectAttendanceCommand request,
        CancellationToken cancellationToken)
    {
        var currentUserId = _currentUser.PersonaId;
        if (string.IsNullOrEmpty(currentUserId) || !Guid.TryParse(currentUserId, out var rejecterGuid))
        {
            return RejectAttendanceResult.Failure("Usuario no autenticado");
        }

        // Rechazar es escritura destructiva: invalida una marca y la firma con el id de
        // quien rechaza. Sin acotar por empresa, el ADMIN de una podia anular las de otra.
        var alcance = await AlcanceDeEmpresa.DeQuienPreguntaAsync(_currentUser, _tenantContext, _roles);

        var attendance = await _context.Attendances
            .Include(a => a.Group)
            .FirstOrDefaultAsync(
                a => a.AttendanceId == request.AttendanceId
                     && (alcance == null || a.TenantId == alcance),
                cancellationToken);

        if (attendance == null)
        {
            return RejectAttendanceResult.Failure("Asistencia no encontrada");
        }

        if (attendance.Status != AttendanceStatus.PendingApproval)
        {
            return RejectAttendanceResult.Failure("Esta asistencia no requiere aprobación");
        }

        // Verify permission to reject
        var canReject = await CanRejectAsync(rejecterGuid, attendance.GroupId, cancellationToken);
        if (!canReject)
        {
            return RejectAttendanceResult.Failure("No tienes permiso para rechazar esta asistencia");
        }

        // Reject the attendance
        attendance.Status = AttendanceStatus.Rejected;
        attendance.RequiresApproval = false;
        attendance.ApprovedByPersonaId = rejecterGuid;
        attendance.ApprovedAt = DateTime.UtcNow;
        attendance.ApprovalNotes = request.Reason ?? "Rechazada por supervisor";
        attendance.LastModifiedBy = currentUserId;

        await _context.SaveChangesAsync(cancellationToken);

        return RejectAttendanceResult.Success(attendance.AttendanceId);
    }

    private async Task<bool> CanRejectAsync(Guid rejecterId, Guid groupId, CancellationToken ct)
    {
        var rejecter = await _context.Personas
            .Include(p => p.PersonaRoles)
                .ThenInclude(pr => pr.Role)
            .FirstOrDefaultAsync(p => p.PersonaId == rejecterId, ct);

        if (rejecter == null) return false;

        var roleKeys = rejecter.PersonaRoles
            .Where(pr => pr.IsActive)
            .Select(pr => pr.Role?.RoleKey)
            .ToList();

        // Super Admin and Admin can reject anything
        if (roleKeys.Contains("SUPER_ADMIN") || roleKeys.Contains("ADMIN"))
        {
            return true;
        }

        // Director can reject only their groups
        if (roleKeys.Contains("DIRECTOR"))
        {
            var isDirectorOfGroup = await _context.Groups
                .AnyAsync(g => g.GroupId == groupId && g.DirectorPersonaId == rejecterId, ct);
            return isDirectorOfGroup;
        }

        return false;
    }
}
