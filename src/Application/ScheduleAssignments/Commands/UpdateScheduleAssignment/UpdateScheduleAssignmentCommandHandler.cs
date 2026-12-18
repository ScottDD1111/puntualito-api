using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Application.ScheduleAssignments.Commands.UpdateScheduleAssignment;

public class UpdateScheduleAssignmentCommandHandler : IRequestHandler<UpdateScheduleAssignmentCommand, ScheduleAssignmentResult>
{
    private readonly IApplicationDbContext _context;
    private readonly IUser _currentUserService;
    private readonly IAppLogger _logger;
    private readonly IRolePermissionService _permissionService;

    public UpdateScheduleAssignmentCommandHandler(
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

    public async Task<ScheduleAssignmentResult> Handle(UpdateScheduleAssignmentCommand request, CancellationToken cancellationToken)
    {
        try
        {
            _logger.LogInformation("Updating schedule assignment {ScheduleAssignmentId}",
                typeof(UpdateScheduleAssignmentCommandHandler), request.ScheduleAssignmentId);

            // 1. Validate authentication
            var currentUserId = _currentUserService.PersonaId;
            if (string.IsNullOrEmpty(currentUserId) || !Guid.TryParse(currentUserId, out var currentUserGuid))
            {
                return ScheduleAssignmentResult.Failure("Usuario no autenticado");
            }

            var currentPersona = await _context.Personas
                .FirstOrDefaultAsync(p => p.PersonaId == currentUserGuid, cancellationToken);

            if (currentPersona == null)
            {
                return ScheduleAssignmentResult.Failure("Usuario actual no encontrado");
            }

            // 2. Validate permissions
            var userRoles = await _permissionService.GetUserActiveRolesAsync(currentUserGuid);
            var isAdmin = userRoles.Contains("ADMIN") || userRoles.Contains("SUPER_ADMIN");
            var isLeaderOrDirector = userRoles.Contains("LEADER") || userRoles.Contains("DIRECTOR");

            if (!isAdmin && !isLeaderOrDirector)
            {
                return ScheduleAssignmentResult.Failure("No tiene permisos para actualizar asignaciones de horario");
            }

            // 3. Find the existing assignment
            var assignment = await _context.ScheduleAssignments
                .FirstOrDefaultAsync(sa => sa.ScheduleAssignmentId == request.ScheduleAssignmentId && !sa.Archived, cancellationToken);

            if (assignment == null)
            {
                return ScheduleAssignmentResult.Failure("La asignación de horario no existe");
            }

            // 4. Validate tenant access
            if (currentPersona.TenantId != null && assignment.TenantId != currentPersona.TenantId)
            {
                return ScheduleAssignmentResult.Failure("No tiene acceso a esta asignación de horario");
            }

            // 4.1 Validate LEADER/DIRECTOR can only manage their own groups/persons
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
                            return ScheduleAssignmentResult.Failure("Solo puede actualizar asignaciones de grupos donde es líder o director");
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
                                return ScheduleAssignmentResult.Failure("Solo puede actualizar asignaciones de personas en grupos donde es líder o director");
                            }
                        }
                    }
                }
            }

            // 5. Validate shift template if changing
            if (request.ShiftTemplateId.HasValue && request.ShiftTemplateId.Value != assignment.ShiftTemplateId)
            {
                var shiftTemplate = await _context.ShiftTemplates
                    .FirstOrDefaultAsync(s => s.ShiftTemplateId == request.ShiftTemplateId.Value &&
                                             s.TenantId == assignment.TenantId &&
                                             s.IsActive &&
                                             !s.Archived, cancellationToken);

                if (shiftTemplate == null)
                {
                    return ScheduleAssignmentResult.Failure("La plantilla de turno no existe o no está activa");
                }
            }

            // 6. Determine new values
            var newDayOfWeek = request.DayOfWeek ?? assignment.DayOfWeek;
            var newEffectiveFrom = request.EffectiveFrom ?? assignment.EffectiveFrom;
            var newEffectiveTo = request.EffectiveTo ?? assignment.EffectiveTo;
            var newShiftTemplateId = request.ShiftTemplateId ?? assignment.ShiftTemplateId;

            // 7. Validate date range
            if (newEffectiveTo.HasValue && newEffectiveTo < newEffectiveFrom)
            {
                return ScheduleAssignmentResult.Failure("La fecha de fin no puede ser anterior a la fecha de inicio");
            }

            // 8. Check for overlapping assignments (excluding current)
            var dayOrDateChanged = request.DayOfWeek.HasValue || request.EffectiveFrom.HasValue || request.EffectiveTo.HasValue;

            if (dayOrDateChanged)
            {
                var overlappingQuery = _context.ScheduleAssignments
                    .Where(sa => sa.TenantId == assignment.TenantId &&
                                sa.ScheduleAssignmentId != request.ScheduleAssignmentId &&
                                sa.DayOfWeek == newDayOfWeek &&
                                sa.IsActive &&
                                !sa.Archived &&
                                sa.EffectiveFrom <= (newEffectiveTo ?? DateOnly.MaxValue) &&
                                (sa.EffectiveTo == null || sa.EffectiveTo >= newEffectiveFrom));

                if (assignment.GroupId.HasValue)
                {
                    overlappingQuery = overlappingQuery.Where(sa => sa.GroupId == assignment.GroupId);
                }
                else
                {
                    overlappingQuery = overlappingQuery.Where(sa => sa.PersonaId == assignment.PersonaId);
                }

                var hasOverlap = await overlappingQuery.AnyAsync(cancellationToken);
                if (hasOverlap)
                {
                    return ScheduleAssignmentResult.Failure("Ya existe otra asignación activa para este día en el período especificado");
                }
            }

            // 9. Apply updates
            if (request.ShiftTemplateId.HasValue)
            {
                assignment.ShiftTemplateId = request.ShiftTemplateId.Value;
            }

            if (request.DayOfWeek.HasValue)
            {
                assignment.DayOfWeek = request.DayOfWeek.Value;
            }

            if (request.EffectiveFrom.HasValue)
            {
                assignment.EffectiveFrom = request.EffectiveFrom.Value;
            }

            if (request.EffectiveTo.HasValue)
            {
                assignment.EffectiveTo = request.EffectiveTo.Value;
            }

            if (request.Priority.HasValue)
            {
                assignment.Priority = request.Priority.Value;
            }

            if (request.IsActive.HasValue)
            {
                assignment.IsActive = request.IsActive.Value;
            }

            await _context.SaveChangesAsync(cancellationToken);

            _logger.LogInformation("Schedule assignment updated successfully: {ScheduleAssignmentId}",
                typeof(UpdateScheduleAssignmentCommandHandler), assignment.ScheduleAssignmentId);

            // 10. Load related data for response
            var shiftTemplateData = await _context.ShiftTemplates
                .Where(s => s.ShiftTemplateId == assignment.ShiftTemplateId)
                .Select(s => new { s.Name, s.Code, s.StartTime, s.EndTime })
                .FirstOrDefaultAsync(cancellationToken);

            string? groupName = null;
            string? personName = null;

            if (assignment.GroupId.HasValue)
            {
                groupName = await _context.Groups
                    .Where(g => g.GroupId == assignment.GroupId.Value)
                    .Select(g => g.Name)
                    .FirstOrDefaultAsync(cancellationToken);
            }

            if (assignment.PersonaId.HasValue)
            {
                var persona = await _context.Personas
                    .Where(p => p.PersonaId == assignment.PersonaId.Value)
                    .Select(p => new { p.FirstName, p.LastName })
                    .FirstOrDefaultAsync(cancellationToken);

                personName = persona != null ? $"{persona.FirstName} {persona.LastName}" : null;
            }

            // 11. Prepare response
            var dto = new ScheduleAssignmentDto
            {
                ScheduleAssignmentId = assignment.ScheduleAssignmentId,
                TenantId = assignment.TenantId,
                ShiftTemplateId = assignment.ShiftTemplateId,
                ShiftTemplateName = shiftTemplateData?.Name ?? string.Empty,
                ShiftTemplateCode = shiftTemplateData?.Code ?? string.Empty,
                ShiftStartTime = shiftTemplateData?.StartTime ?? default,
                ShiftEndTime = shiftTemplateData?.EndTime ?? default,
                GroupId = assignment.GroupId,
                GroupName = groupName,
                PersonId = assignment.PersonaId,
                PersonName = personName,
                DayOfWeek = assignment.DayOfWeek,
                DayOfWeekName = GetDayOfWeekName(assignment.DayOfWeek),
                EffectiveFrom = assignment.EffectiveFrom,
                EffectiveTo = assignment.EffectiveTo,
                Priority = assignment.Priority,
                IsActive = assignment.IsActive,
                Created = assignment.Created,
                LastModified = assignment.LastModified
            };

            return ScheduleAssignmentResult.Success(assignment.ScheduleAssignmentId, dto);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating schedule assignment {ScheduleAssignmentId}",
                typeof(UpdateScheduleAssignmentCommandHandler), request.ScheduleAssignmentId);
            return ScheduleAssignmentResult.Failure("Error interno del sistema al actualizar la asignación de horario");
        }
    }

    private static string GetDayOfWeekName(WorkDayOfWeek day) => day switch
    {
        WorkDayOfWeek.Monday => "Lunes",
        WorkDayOfWeek.Tuesday => "Martes",
        WorkDayOfWeek.Wednesday => "Miércoles",
        WorkDayOfWeek.Thursday => "Jueves",
        WorkDayOfWeek.Friday => "Viernes",
        WorkDayOfWeek.Saturday => "Sábado",
        WorkDayOfWeek.Sunday => "Domingo",
        _ => day.ToString()
    };
}
