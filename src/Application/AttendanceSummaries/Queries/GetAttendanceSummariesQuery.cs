using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Common.Models;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Application.AttendanceSummaries.Queries;

public class GetAttendanceSummariesQuery : IRequest<PaginatedList<AttendanceSummaryDto>>
{
    public int PageNumber { get; set; } = 1;
    public int PageSize { get; set; } = 10;
    public Guid? GroupId { get; set; }
    public Guid? PersonaId { get; set; }
    public DateOnly? StartDate { get; set; }
    public DateOnly? EndDate { get; set; }
    public bool? WasLate { get; set; }
    public bool? WasAbsent { get; set; }
}

public class GetAttendanceSummariesQueryHandler : IRequestHandler<GetAttendanceSummariesQuery, PaginatedList<AttendanceSummaryDto>>
{
    private readonly IApplicationDbContext _context;
    private readonly IUser _currentUserService;
    private readonly IAppLogger _logger;

    public GetAttendanceSummariesQueryHandler(
        IApplicationDbContext context,
        IUser currentUserService,
        IAppLogger logger)
    {
        _context = context;
        _currentUserService = currentUserService;
        _logger = logger;
    }

    public async Task<PaginatedList<AttendanceSummaryDto>> Handle(GetAttendanceSummariesQuery request, CancellationToken cancellationToken)
    {
        _logger.LogInformation("Getting attendance summaries page {PageNumber}", typeof(GetAttendanceSummariesQueryHandler), request.PageNumber);

        // Get current user's tenant
        var currentUserId = _currentUserService.PersonaId;
        if (string.IsNullOrEmpty(currentUserId) || !Guid.TryParse(currentUserId, out var currentUserGuid))
        {
            return new PaginatedList<AttendanceSummaryDto>(new List<AttendanceSummaryDto>(), 0, request.PageNumber, request.PageSize);
        }

        var currentUser = await _context.Personas
            .FirstOrDefaultAsync(u => u.PersonaId == currentUserGuid, cancellationToken);

        if (currentUser == null)
        {
            return new PaginatedList<AttendanceSummaryDto>(new List<AttendanceSummaryDto>(), 0, request.PageNumber, request.PageSize);
        }

        // Build query
        var query = _context.DailyAttendanceSummaries
            .Include(d => d.Persona)
            .Include(d => d.ResolvedShiftTemplate)
            .Where(d => !d.Archived)
            .AsQueryable();

        // Filter by tenant (unless SUPER_ADMIN)
        if (currentUser.TenantId != null)
        {
            query = query.Where(d => d.TenantId == currentUser.TenantId);
        }

        // Apply filters
        if (request.PersonaId.HasValue)
        {
            query = query.Where(d => d.PersonaId == request.PersonaId);
        }

        if (request.GroupId.HasValue)
        {
            query = query.Where(d => d.Persona.GroupId == request.GroupId);
        }

        if (request.StartDate.HasValue)
        {
            query = query.Where(d => d.WorkDate >= request.StartDate);
        }

        if (request.EndDate.HasValue)
        {
            query = query.Where(d => d.WorkDate <= request.EndDate);
        }

        if (request.WasLate.HasValue)
        {
            query = query.Where(d => d.WasLate == request.WasLate);
        }

        if (request.WasAbsent.HasValue)
        {
            query = query.Where(d => d.WasAbsent == request.WasAbsent);
        }

        // Order by date descending
        query = query.OrderByDescending(d => d.WorkDate).ThenBy(d => d.Persona.LastName);

        // Get total count
        var totalCount = await query.CountAsync(cancellationToken);

        // Get page
        var items = await query
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(d => new AttendanceSummaryDto
            {
                DailyAttendanceSummaryId = d.DailyAttendanceSummaryId,
                TenantId = d.TenantId,
                PersonId = d.PersonaId,
                PersonName = d.Persona.FirstName + " " + d.Persona.LastName,
                DocumentNumber = d.Persona.DocumentNumber,
                EmployeeNumber = d.Persona.EmployeeNumber,
                WorkDate = d.WorkDate,
                IsScheduledToWork = d.IsScheduledToWork,
                ShiftName = d.ResolvedShiftTemplate != null ? d.ResolvedShiftTemplate.Name : null,
                ExpectedStartTime = d.ExpectedStartTime,
                ExpectedEndTime = d.ExpectedEndTime,
                ActualStartTime = d.ActualStartTime,
                ActualEndTime = d.ActualEndTime,
                MinutesWorked = d.MinutesWorked,
                SnappedStartTime = d.SnappedStartTime,
                SnappedEndTime = d.SnappedEndTime,
                MinutesRegular = d.MinutesRegular,
                MinutesOvertimePre = d.MinutesOvertimePre,
                MinutesOvertimePost = d.MinutesOvertimePost,
                MinutesLate = d.MinutesLate,
                MinutesEarly = d.MinutesEarly,
                MinutesOvertime = d.MinutesOvertime,
                MinutesOvertimePayable = d.MinutesOvertimePayable,
                MinutesOvertimeApproved = d.MinutesOvertimeApproved,
                IsCheckOutMissing = d.IsCheckOutMissing,
                WasAbsent = d.WasAbsent,
                WasOnTime = d.WasOnTime,
                WasLate = d.WasLate,
                WasExcused = d.WasExcused,
                HasPendingOvertimeApproval = d.HasPendingOvertimeApproval,
                OvertimeBelowMinimumThreshold = d.OvertimeBelowMinimumThreshold,
                OvertimeApproved = d.OvertimeApproved,
                OvertimeApprovedByPersonaId = d.OvertimeApprovedByPersonaId,
                OvertimeApprovedAt = d.OvertimeApprovedAt,
                OvertimeApprovalNotes = d.OvertimeApprovalNotes,
                ResolutionSource = d.ResolutionSource
            })
            .ToListAsync(cancellationToken);

        return new PaginatedList<AttendanceSummaryDto>(items, totalCount, request.PageNumber, request.PageSize);
    }
}
