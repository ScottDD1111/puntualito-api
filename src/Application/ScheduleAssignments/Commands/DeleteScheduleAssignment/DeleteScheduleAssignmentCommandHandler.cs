using CleanArchitecture.Application.Common.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Application.ScheduleAssignments.Commands.DeleteScheduleAssignment;

public class DeleteScheduleAssignmentCommandHandler : IRequestHandler<DeleteScheduleAssignmentCommand, DeleteScheduleAssignmentResult>
{
    private readonly IApplicationDbContext _context;
    private readonly IUser _currentUserService;
    private readonly IAppLogger _logger;
    private readonly IRolePermissionService _permissionService;

    public DeleteScheduleAssignmentCommandHandler(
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

    public async Task<DeleteScheduleAssignmentResult> Handle(DeleteScheduleAssignmentCommand request, CancellationToken cancellationToken)
    {
        try
        {
            _logger.LogInformation("Deleting schedule assignment {ScheduleAssignmentId}", typeof(DeleteScheduleAssignmentCommandHandler), request.ScheduleAssignmentId);

            // 1. Validate authentication
            var currentUserId = _currentUserService.PersonaId;
            if (string.IsNullOrEmpty(currentUserId) || !Guid.TryParse(currentUserId, out var currentUserGuid))
            {
                return DeleteScheduleAssignmentResult.Failure("Usuario no autenticado");
            }

            var currentPersona = await _context.Personas
                .FirstOrDefaultAsync(p => p.PersonaId == currentUserGuid, cancellationToken);

            if (currentPersona == null)
            {
                return DeleteScheduleAssignmentResult.Failure("Usuario actual no encontrado");
            }

            // 2. Validate permissions
            var userRoles = await _permissionService.GetUserActiveRolesAsync(currentUserGuid);
            var isAdmin = userRoles.Contains("ADMIN") || userRoles.Contains("SUPER_ADMIN");
            var isLeaderOrDirector = userRoles.Contains("LEADER") || userRoles.Contains("DIRECTOR");

            if (!isAdmin && !isLeaderOrDirector)
            {
                return DeleteScheduleAssignmentResult.Failure("No tiene permisos para eliminar asignaciones de horario");
            }

            // 3. Find the assignment
            var assignment = await _context.ScheduleAssignments
                .FirstOrDefaultAsync(s => s.ScheduleAssignmentId == request.ScheduleAssignmentId && !s.Archived, cancellationToken);

            if (assignment == null)
            {
                return DeleteScheduleAssignmentResult.Failure("Asignación de horario no encontrada");
            }

            // 4. Validate tenant access
            if (currentPersona.TenantId != null && currentPersona.TenantId != assignment.TenantId)
            {
                return DeleteScheduleAssignmentResult.Failure("No tiene permisos para eliminar esta asignación de horario");
            }

            // 4.1 Validate LEADER/DIRECTOR can only delete assignments from their own groups/persons
            if (!isAdmin)
            {
                if (assignment.GroupId.HasValue)
                {
                    var group = await _context.Groups
                        .FirstOrDefaultAsync(g => g.GroupId == assignment.GroupId.Value && !g.Archived, cancellationToken);

                    if (group != null)
                    {
                        var isGroupLeader = group.LeaderPersonaId == currentUserGuid;
                        var isGroupDirector = group.DirectorPersonaId == currentUserGuid;

                        if (!isGroupLeader && !isGroupDirector)
                        {
                            return DeleteScheduleAssignmentResult.Failure("Solo puede eliminar asignaciones de grupos donde es líder o director");
                        }
                    }
                }
                else if (assignment.PersonaId.HasValue)
                {
                    var person = await _context.Personas
                        .FirstOrDefaultAsync(p => p.PersonaId == assignment.PersonaId.Value && !p.Archived, cancellationToken);

                    if (person?.GroupId.HasValue == true)
                    {
                        var personGroup = await _context.Groups
                            .FirstOrDefaultAsync(g => g.GroupId == person.GroupId.Value && !g.Archived, cancellationToken);

                        if (personGroup != null)
                        {
                            var isGroupLeader = personGroup.LeaderPersonaId == currentUserGuid;
                            var isGroupDirector = personGroup.DirectorPersonaId == currentUserGuid;

                            if (!isGroupLeader && !isGroupDirector)
                            {
                                return DeleteScheduleAssignmentResult.Failure("Solo puede eliminar asignaciones de personas en grupos donde es líder o director");
                            }
                        }
                    }
                }
            }

            // 5. Soft delete (archive)
            assignment.Archived = true;
            assignment.IsActive = false;

            await _context.SaveChangesAsync(cancellationToken);

            _logger.LogInformation("Schedule assignment deleted (archived) successfully: {ScheduleAssignmentId}",
                typeof(DeleteScheduleAssignmentCommandHandler), assignment.ScheduleAssignmentId);

            return DeleteScheduleAssignmentResult.Success();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting schedule assignment {ScheduleAssignmentId}",
                typeof(DeleteScheduleAssignmentCommandHandler), request.ScheduleAssignmentId);
            return DeleteScheduleAssignmentResult.Failure("Error interno del sistema al eliminar la asignación de horario");
        }
    }
}
