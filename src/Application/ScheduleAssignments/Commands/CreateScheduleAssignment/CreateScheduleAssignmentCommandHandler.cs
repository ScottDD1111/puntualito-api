using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Application.ScheduleAssignments.Commands.CreateScheduleAssignment;

public class CreateScheduleAssignmentCommandHandler : IRequestHandler<CreateScheduleAssignmentCommand, ScheduleAssignmentResult>
{
    private readonly IApplicationDbContext _context;
    private readonly IUser _currentUserService;
    private readonly IAppLogger _logger;
    private readonly IRolePermissionService _permissionService;

    public CreateScheduleAssignmentCommandHandler(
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

    public async Task<ScheduleAssignmentResult> Handle(CreateScheduleAssignmentCommand request, CancellationToken cancellationToken)
    {
        try
        {
            _logger.LogInformation("Creating schedule assignment", typeof(CreateScheduleAssignmentCommandHandler));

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
                return ScheduleAssignmentResult.Failure("No tiene permisos para crear asignaciones de horario");
            }

            // 3. Validate mutual exclusivity
            if ((request.GroupId == null && request.PersonaId == null) ||
                (request.GroupId != null && request.PersonaId != null))
            {
                return ScheduleAssignmentResult.Failure("Debe especificar GroupId O PersonaId, pero no ambos ni ninguno");
            }

            // 4. Determine target tenant
            Guid targetTenantId;
            if (currentPersona.TenantId == null)
            {
                if (!request.TenantId.HasValue)
                {
                    return ScheduleAssignmentResult.Failure("Debe especificar un TenantId como usuario global");
                }
                targetTenantId = request.TenantId.Value;
            }
            else
            {
                targetTenantId = currentPersona.TenantId.Value;
            }

            // 5. Validate shift template exists and belongs to tenant
            var shiftTemplate = await _context.ShiftTemplates
                .FirstOrDefaultAsync(s => s.ShiftTemplateId == request.ShiftTemplateId &&
                                         s.TenantId == targetTenantId &&
                                         s.IsActive &&
                                         !s.Archived, cancellationToken);

            if (shiftTemplate == null)
            {
                return ScheduleAssignmentResult.Failure("La plantilla de turno no existe o no está activa");
            }

            // 6. Validate group or person exists
            string? groupName = null;
            string? personName = null;

            if (request.GroupId.HasValue)
            {
                var group = await _context.Groups
                    .FirstOrDefaultAsync(g => g.GroupId == request.GroupId.Value &&
                                             g.TenantId == targetTenantId &&
                                             g.IsActive &&
                                             !g.Archived, cancellationToken);

                if (group == null)
                {
                    return ScheduleAssignmentResult.Failure("El grupo no existe o no está activo");
                }
                groupName = group.Name;

                // Validate LEADER/DIRECTOR can only manage their own groups
                if (!isAdmin)
                {
                    var isGroupLeader = group.LeaderPersonaId == currentUserGuid;
                    var isGroupDirector = group.DirectorPersonaId == currentUserGuid;

                    if (!isGroupLeader && !isGroupDirector)
                    {
                        return ScheduleAssignmentResult.Failure("Solo puede crear asignaciones para grupos donde es líder o director");
                    }
                }
            }

            if (request.PersonaId.HasValue)
            {
                var person = await _context.Personas
                    .FirstOrDefaultAsync(p => p.PersonaId == request.PersonaId.Value &&
                                             p.TenantId == targetTenantId &&
                                             p.IsActive &&
                                             !p.Archived, cancellationToken);

                if (person == null)
                {
                    return ScheduleAssignmentResult.Failure("La persona no existe o no está activa");
                }
                personName = $"{person.FirstName} {person.LastName}";

                // Validate LEADER/DIRECTOR can only manage persons in their groups
                if (!isAdmin && person.GroupId.HasValue)
                {
                    var personGroup = await _context.Groups
                        .FirstOrDefaultAsync(g => g.GroupId == person.GroupId.Value && !g.Archived, cancellationToken);

                    if (personGroup != null)
                    {
                        var isGroupLeader = personGroup.LeaderPersonaId == currentUserGuid;
                        var isGroupDirector = personGroup.DirectorPersonaId == currentUserGuid;

                        if (!isGroupLeader && !isGroupDirector)
                        {
                            return ScheduleAssignmentResult.Failure("Solo puede crear asignaciones para personas de grupos donde es líder o director");
                        }
                    }
                }
            }

            // 7. Validate date range
            if (request.EffectiveTo.HasValue && request.EffectiveTo < request.EffectiveFrom)
            {
                return ScheduleAssignmentResult.Failure("La fecha de fin no puede ser anterior a la fecha de inicio");
            }

            // 8. Check for overlapping assignments
            var overlappingQuery = _context.ScheduleAssignments
                .Where(sa => sa.TenantId == targetTenantId &&
                            sa.DayOfWeek == request.DayOfWeek &&
                            sa.IsActive &&
                            !sa.Archived &&
                            sa.EffectiveFrom <= (request.EffectiveTo ?? DateOnly.MaxValue) &&
                            (sa.EffectiveTo == null || sa.EffectiveTo >= request.EffectiveFrom));

            if (request.GroupId.HasValue)
            {
                overlappingQuery = overlappingQuery.Where(sa => sa.GroupId == request.GroupId);
            }
            else
            {
                overlappingQuery = overlappingQuery.Where(sa => sa.PersonaId == request.PersonaId);
            }

            var hasOverlap = await overlappingQuery.AnyAsync(cancellationToken);
            if (hasOverlap)
            {
                return ScheduleAssignmentResult.Failure("Ya existe una asignación activa para este día en el período especificado");
            }

            // 9. Create the assignment
            var newAssignment = new ScheduleAssignment
            {
                ScheduleAssignmentId = Guid.NewGuid(),
                TenantId = targetTenantId,
                ShiftTemplateId = request.ShiftTemplateId,
                GroupId = request.GroupId,
                PersonaId = request.PersonaId,
                DayOfWeek = request.DayOfWeek,
                EffectiveFrom = request.EffectiveFrom,
                EffectiveTo = request.EffectiveTo,
                Priority = request.Priority,
                IsActive = true
            };

            _context.ScheduleAssignments.Add(newAssignment);
            await _context.SaveChangesAsync(cancellationToken);

            _logger.LogInformation("Schedule assignment created successfully: {ScheduleAssignmentId}",
                typeof(CreateScheduleAssignmentCommandHandler), newAssignment.ScheduleAssignmentId);

            // 10. Prepare response
            var dto = new ScheduleAssignmentDto
            {
                ScheduleAssignmentId = newAssignment.ScheduleAssignmentId,
                TenantId = newAssignment.TenantId,
                ShiftTemplateId = newAssignment.ShiftTemplateId,
                ShiftTemplateName = shiftTemplate.Name,
                ShiftTemplateCode = shiftTemplate.Code,
                ShiftStartTime = shiftTemplate.StartTime,
                ShiftEndTime = shiftTemplate.EndTime,
                GroupId = newAssignment.GroupId,
                GroupName = groupName,
                PersonId = newAssignment.PersonaId,
                PersonName = personName,
                DayOfWeek = newAssignment.DayOfWeek,
                DayOfWeekName = GetDayOfWeekName(newAssignment.DayOfWeek),
                EffectiveFrom = newAssignment.EffectiveFrom,
                EffectiveTo = newAssignment.EffectiveTo,
                Priority = newAssignment.Priority,
                IsActive = newAssignment.IsActive,
                Created = newAssignment.Created,
                LastModified = newAssignment.LastModified
            };

            return ScheduleAssignmentResult.Success(newAssignment.ScheduleAssignmentId, dto);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating schedule assignment",
                typeof(CreateScheduleAssignmentCommandHandler));
            return ScheduleAssignmentResult.Failure("Error interno del sistema al crear la asignación de horario");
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
