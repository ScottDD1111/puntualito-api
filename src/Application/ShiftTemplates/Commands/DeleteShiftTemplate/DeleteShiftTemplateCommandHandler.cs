using CleanArchitecture.Application.Common.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Application.ShiftTemplates.Commands.DeleteShiftTemplate;

public class DeleteShiftTemplateCommandHandler : IRequestHandler<DeleteShiftTemplateCommand, DeleteShiftTemplateResult>
{
    private readonly IApplicationDbContext _context;
    private readonly IUser _currentUserService;
    private readonly IAppLogger _logger;
    private readonly IRolePermissionService _permissionService;

    public DeleteShiftTemplateCommandHandler(
        IApplicationDbContext context,
        IUser currentUserService,
        IAppLogger logger,
        IRolePermissionService permissionService)
    {
        _context = context;
        _currentUserService = currentUserService;
        _logger = logger;
        _permissionService = permissionService;
    }

    public async Task<DeleteShiftTemplateResult> Handle(DeleteShiftTemplateCommand request, CancellationToken cancellationToken)
    {
        try
        {
            _logger.LogInformation("Deleting shift template {ShiftTemplateId}", typeof(DeleteShiftTemplateCommandHandler), request.ShiftTemplateId);

            // 1. Validate authentication
            var currentUserId = _currentUserService.PersonaId;
            if (string.IsNullOrEmpty(currentUserId) || !Guid.TryParse(currentUserId, out var currentUserGuid))
            {
                return DeleteShiftTemplateResult.Failure("Usuario no autenticado");
            }

            var currentPersona = await _context.Personas
                .FirstOrDefaultAsync(p => p.PersonaId == currentUserGuid, cancellationToken);

            if (currentPersona == null)
            {
                return DeleteShiftTemplateResult.Failure("Usuario actual no encontrado");
            }

            // 2. Validate permissions
            var userRoles = await _permissionService.GetUserActiveRolesAsync(currentUserGuid);
            var canDelete = userRoles.Contains("ADMIN") || userRoles.Contains("SUPER_ADMIN");

            if (!canDelete)
            {
                return DeleteShiftTemplateResult.Failure("Solo administradores pueden eliminar plantillas de turno");
            }

            // 3. Find the template
            var template = await _context.ShiftTemplates
                .FirstOrDefaultAsync(s => s.ShiftTemplateId == request.ShiftTemplateId && !s.Archived, cancellationToken);

            if (template == null)
            {
                return DeleteShiftTemplateResult.Failure("Plantilla de turno no encontrada");
            }

            // 4. Validate tenant access
            if (currentPersona.TenantId != null && currentPersona.TenantId != template.TenantId)
            {
                return DeleteShiftTemplateResult.Failure("No tiene permisos para eliminar esta plantilla de turno");
            }

            // 5. Check if template is in use
            var hasActiveAssignments = await _context.ScheduleAssignments
                .AnyAsync(sa => sa.ShiftTemplateId == request.ShiftTemplateId && sa.IsActive && !sa.Archived, cancellationToken);

            if (hasActiveAssignments)
            {
                return DeleteShiftTemplateResult.Failure("No se puede eliminar la plantilla porque tiene asignaciones activas. Desactive las asignaciones primero.");
            }

            // 6. Soft delete (archive)
            template.Archived = true;
            template.IsActive = false;

            await _context.SaveChangesAsync(cancellationToken);

            _logger.LogInformation("Shift template deleted (archived) successfully: {ShiftTemplateId}",
                typeof(DeleteShiftTemplateCommandHandler), template.ShiftTemplateId);

            return DeleteShiftTemplateResult.Success();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting shift template {ShiftTemplateId}",
                typeof(DeleteShiftTemplateCommandHandler), request.ShiftTemplateId);
            return DeleteShiftTemplateResult.Failure("Error interno del sistema al eliminar la plantilla de turno");
        }
    }
}
