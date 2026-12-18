using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Common.Models;
using CleanArchitecture.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Application.ScheduleAssignments.Queries;

public class GetScheduleAssignmentsQuery : IRequest<PaginatedList<ScheduleAssignmentDto>>
{
    public int PageNumber { get; set; } = 1;
    public int PageSize { get; set; } = 10;
    public Guid? GroupId { get; set; }
    public Guid? PersonaId { get; set; }
    public Guid? ShiftTemplateId { get; set; }
    public WorkDayOfWeek? DayOfWeek { get; set; }
    public bool? IsActive { get; set; }
    public DateOnly? EffectiveDate { get; set; }
}

public class GetScheduleAssignmentsQueryHandler : IRequestHandler<GetScheduleAssignmentsQuery, PaginatedList<ScheduleAssignmentDto>>
{
    private readonly IApplicationDbContext _context;
    private readonly IUser _currentUserService;
    private readonly IAppLogger _logger;

    public GetScheduleAssignmentsQueryHandler(
        IApplicationDbContext context,
        IUser currentUserService,
        IAppLogger logger)
    {
        _context = context;
        _currentUserService = currentUserService;
        _logger = logger;
    }

    public async Task<PaginatedList<ScheduleAssignmentDto>> Handle(GetScheduleAssignmentsQuery request, CancellationToken cancellationToken)
    {
        _logger.LogInformation("Getting schedule assignments page {PageNumber}", typeof(GetScheduleAssignmentsQueryHandler), request.PageNumber);

        // Get current user's tenant
        var currentUserId = _currentUserService.PersonaId;
        if (string.IsNullOrEmpty(currentUserId) || !Guid.TryParse(currentUserId, out var currentUserGuid))
        {
            _logger.LogWarning("No valid PersonaId found for current user", typeof(GetScheduleAssignmentsQueryHandler));
            return new PaginatedList<ScheduleAssignmentDto>(new List<ScheduleAssignmentDto>(), 0, request.PageNumber, request.PageSize);
        }

        var currentPersona = await _context.Personas
            .FirstOrDefaultAsync(p => p.PersonaId == currentUserGuid, cancellationToken);

        if (currentPersona == null)
        {
            _logger.LogWarning("Persona not found for id {PersonaId}", typeof(GetScheduleAssignmentsQueryHandler), currentUserId);
            return new PaginatedList<ScheduleAssignmentDto>(new List<ScheduleAssignmentDto>(), 0, request.PageNumber, request.PageSize);
        }

        // Build query
        var query = _context.ScheduleAssignments
            .Include(sa => sa.ShiftTemplate)
            .Include(sa => sa.Group)
            .Include(sa => sa.Persona)
            .Where(sa => !sa.Archived)
            .AsQueryable();

        // Filter by tenant (unless SUPER_ADMIN)
        if (currentPersona.TenantId != null)
        {
            query = query.Where(sa => sa.TenantId == currentPersona.TenantId);
        }

        // Apply filters
        if (request.GroupId.HasValue)
        {
            // Get personas that belong to this group
            var groupPersonaIds = await _context.Personas
                .Where(p => p.GroupId == request.GroupId && !p.Archived)
                .Select(p => p.PersonaId)
                .ToListAsync(cancellationToken);

            _logger.LogInformation("Found {Count} personas in group {GroupId}", typeof(GetScheduleAssignmentsQueryHandler), groupPersonaIds.Count, request.GroupId);

            // Filter by group OR personas in this group
            query = query.Where(sa =>
                sa.GroupId == request.GroupId ||
                (sa.PersonaId.HasValue && groupPersonaIds.Contains(sa.PersonaId.Value)));
        }

        if (request.PersonaId.HasValue)
        {
            query = query.Where(sa => sa.PersonaId == request.PersonaId);
        }

        if (request.ShiftTemplateId.HasValue)
        {
            query = query.Where(sa => sa.ShiftTemplateId == request.ShiftTemplateId);
        }

        if (request.DayOfWeek.HasValue)
        {
            query = query.Where(sa => sa.DayOfWeek == request.DayOfWeek);
        }

        if (request.IsActive.HasValue)
        {
            query = query.Where(sa => sa.IsActive == request.IsActive);
        }

        if (request.EffectiveDate.HasValue)
        {
            var date = request.EffectiveDate.Value;
            query = query.Where(sa => sa.EffectiveFrom <= date &&
                                     (sa.EffectiveTo == null || sa.EffectiveTo >= date));
        }

        // Order by priority then day
        query = query.OrderBy(sa => sa.Priority).ThenBy(sa => sa.DayOfWeek);

        // Get total count
        var totalCount = await query.CountAsync(cancellationToken);

        // Get page
        var items = await query
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(sa => new ScheduleAssignmentDto
            {
                ScheduleAssignmentId = sa.ScheduleAssignmentId,
                TenantId = sa.TenantId,
                ShiftTemplateId = sa.ShiftTemplateId,
                ShiftTemplateName = sa.ShiftTemplate.Name,
                ShiftTemplateCode = sa.ShiftTemplate.Code,
                ShiftStartTime = sa.ShiftTemplate.StartTime,
                ShiftEndTime = sa.ShiftTemplate.EndTime,
                GroupId = sa.GroupId,
                GroupName = sa.Group != null ? sa.Group.Name : null,
                PersonId = sa.PersonaId,
                PersonName = sa.Persona != null ? sa.Persona.FirstName + " " + sa.Persona.LastName : null,
                DayOfWeek = sa.DayOfWeek,
                DayOfWeekName = GetDayOfWeekName(sa.DayOfWeek),
                EffectiveFrom = sa.EffectiveFrom,
                EffectiveTo = sa.EffectiveTo,
                Priority = sa.Priority,
                IsActive = sa.IsActive,
                Created = sa.Created,
                LastModified = sa.LastModified
            })
            .ToListAsync(cancellationToken);

        _logger.LogInformation("Returning {Count} schedule assignments (total: {Total})", typeof(GetScheduleAssignmentsQueryHandler), items.Count, totalCount);

        return new PaginatedList<ScheduleAssignmentDto>(items, totalCount, request.PageNumber, request.PageSize);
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
