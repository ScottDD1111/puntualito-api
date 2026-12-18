using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using CleanArchitecture.Domain.Helpers;

namespace CleanArchitecture.Infrastructure.Services.Schedule;

public class ScheduleResolutionService : IScheduleResolutionService
{
    private readonly IApplicationDbContext _context;
    private readonly IAppLogger _logger;

    public ScheduleResolutionService(IApplicationDbContext context, IAppLogger logger)
    {
        _context = context;
        _logger = logger;
    }

    public async Task<ResolvedScheduleDto?> ResolveScheduleAsync(
        Guid personId,
        DateOnly date,
        CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Resolving schedule for Persona {PersonId} on {Date}",
            typeof(ScheduleResolutionService), personId, date);

        // Convert DateOnly day to WorkDayOfWeek (1-7, Monday-Sunday)
        var dayOfWeek = GetWorkDayOfWeek(date);

        // Step 1: Try to find a person-level assignment (higher priority)
        var personAssignment = await _context.ScheduleAssignments
            .Include(sa => sa.ShiftTemplate)
            .Where(sa => sa.PersonaId == personId &&
                        sa.DayOfWeek == dayOfWeek &&
                        sa.IsActive &&
                        !sa.Archived &&
                        sa.EffectiveFrom <= date &&
                        (sa.EffectiveTo == null || sa.EffectiveTo >= date) &&
                        sa.ShiftTemplate.IsActive &&
                        !sa.ShiftTemplate.Archived)
            .OrderBy(sa => sa.Priority)
            .FirstOrDefaultAsync(cancellationToken);

        if (personAssignment != null)
        {
            _logger.LogInformation("Found person-level schedule for Persona {PersonId}: {ShiftName}",
                typeof(ScheduleResolutionService), personId, personAssignment.ShiftTemplate.Name);

            return MapToDto(personAssignment, "PERSON");
        }

        // Step 2: Get the person's group and try to find a group-level assignment
        var person = await _context.Personas
            .Where(p => p.PersonaId == personId)
            .Select(p => new { p.GroupId })
            .FirstOrDefaultAsync(cancellationToken);

        if (person == null)
        {
            _logger.LogWarning("Person {PersonId} not found",
                typeof(ScheduleResolutionService), personId);
            return null;
        }

        var groupAssignment = await _context.ScheduleAssignments
            .Include(sa => sa.ShiftTemplate)
            .Where(sa => sa.GroupId == person.GroupId &&
                        sa.DayOfWeek == dayOfWeek &&
                        sa.IsActive &&
                        !sa.Archived &&
                        sa.EffectiveFrom <= date &&
                        (sa.EffectiveTo == null || sa.EffectiveTo >= date) &&
                        sa.ShiftTemplate.IsActive &&
                        !sa.ShiftTemplate.Archived)
            .OrderBy(sa => sa.Priority)
            .FirstOrDefaultAsync(cancellationToken);

        if (groupAssignment != null)
        {
            _logger.LogInformation("Found group-level schedule for Persona {PersonId}: {ShiftName}",
                typeof(ScheduleResolutionService), personId, groupAssignment.ShiftTemplate.Name);

            return MapToDto(groupAssignment, "GROUP");
        }

        _logger.LogInformation("No schedule found for Persona {PersonId} on {Date}",
            typeof(ScheduleResolutionService), personId, date);

        return null;
    }

    public async Task<Dictionary<Guid, ResolvedScheduleDto?>> ResolveSchedulesBatchAsync(
        IEnumerable<Guid> personIds,
        DateOnly date,
        CancellationToken cancellationToken = default)
    {
        var personIdList = personIds.ToList();
        var result = new Dictionary<Guid, ResolvedScheduleDto?>();

        _logger.LogInformation("Batch resolving schedules for {Count} persons on {Date}",
            typeof(ScheduleResolutionService), personIdList.Count, date);

        var dayOfWeek = GetWorkDayOfWeek(date);

        // Get all persons with their groups
        var personGroups = await _context.Personas
            .Where(p => personIdList.Contains(p.PersonaId))
            .Select(p => new { p.PersonaId, p.GroupId })
            .ToDictionaryAsync(p => p.PersonaId, p => p.GroupId, cancellationToken);

        // Get all person-level assignments
        var personAssignments = await _context.ScheduleAssignments
            .Include(sa => sa.ShiftTemplate)
            .Where(sa => sa.PersonaId != null &&
                        personIdList.Contains(sa.PersonaId.Value) &&
                        sa.DayOfWeek == dayOfWeek &&
                        sa.IsActive &&
                        !sa.Archived &&
                        sa.EffectiveFrom <= date &&
                        (sa.EffectiveTo == null || sa.EffectiveTo >= date) &&
                        sa.ShiftTemplate.IsActive &&
                        !sa.ShiftTemplate.Archived)
            .OrderBy(sa => sa.Priority)
            .ToListAsync(cancellationToken);

        // Get all group-level assignments for the groups of persons
        var groupIds = personGroups.Values.Where(g => g.HasValue).Select(g => g!.Value).Distinct().ToList();
        var groupAssignments = await _context.ScheduleAssignments
            .Include(sa => sa.ShiftTemplate)
            .Where(sa => sa.GroupId != null &&
                        groupIds.Contains(sa.GroupId.Value) &&
                        sa.DayOfWeek == dayOfWeek &&
                        sa.IsActive &&
                        !sa.Archived &&
                        sa.EffectiveFrom <= date &&
                        (sa.EffectiveTo == null || sa.EffectiveTo >= date) &&
                        sa.ShiftTemplate.IsActive &&
                        !sa.ShiftTemplate.Archived)
            .OrderBy(sa => sa.Priority)
            .ToListAsync(cancellationToken);

        // Group assignments by group
        var groupAssignmentsByGroup = groupAssignments
            .GroupBy(sa => sa.GroupId!.Value)
            .ToDictionary(g => g.Key, g => g.First());

        // Resolve for each person
        foreach (var personId in personIdList)
        {
            // First check for person-level assignment
            var personAssignment = personAssignments
                .FirstOrDefault(sa => sa.PersonaId == personId);

            if (personAssignment != null)
            {
                result[personId] = MapToDto(personAssignment, "PERSON");
                continue;
            }

            // Then check for group-level assignment
            if (personGroups.TryGetValue(personId, out var groupId) &&
                groupId.HasValue &&
                groupAssignmentsByGroup.TryGetValue(groupId.Value, out var groupAssignment))
            {
                result[personId] = MapToDto(groupAssignment, "GROUP");
                continue;
            }

            result[personId] = null;
        }

        return result;
    }

    // Esta conversion era private de esta clase, y por eso estaba copiada a mano en otros
    // tres handlers y faltaba en los dos del /sync. Ahora vive en un solo lugar.
    private static WorkDayOfWeek GetWorkDayOfWeek(DateOnly date) => DiaDeTrabajo.De(date);

    private static ResolvedScheduleDto MapToDto(Domain.Entities.ScheduleAssignment assignment, string source)
    {
        return new ResolvedScheduleDto
        {
            ShiftTemplateId = assignment.ShiftTemplateId,
            ShiftName = assignment.ShiftTemplate.Name,
            ShiftCode = assignment.ShiftTemplate.Code,
            ExpectedStartTime = assignment.ShiftTemplate.StartTime,
            ExpectedEndTime = assignment.ShiftTemplate.EndTime,
            ExitToleranceMinutes = assignment.ShiftTemplate.ExitToleranceMinutes,
            EntryToleranceMinutes = assignment.ShiftTemplate.EntryToleranceMinutes,
            IsFlexible = assignment.ShiftTemplate.IsFlexible,
            MinHoursRequired = assignment.ShiftTemplate.MinHoursRequired,
            BreakMinutes = assignment.ShiftTemplate.BreakMinutes,
            RateMultiplier = assignment.ShiftTemplate.RateMultiplier,
            ResolutionSource = source,
            SourceAssignmentId = assignment.ScheduleAssignmentId
        };
    }
}
