using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Common.Models;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Application.AttendanceSummaries.Queries;

public class GetPendingOvertimeApprovalsQuery : IRequest<PaginatedList<AttendanceSummaryDto>>
{
    public int PageNumber { get; set; } = 1;
    public int PageSize { get; set; } = 20;
    public Guid? GroupId { get; set; }
    public DateOnly? StartDate { get; set; }
    public DateOnly? EndDate { get; set; }
}

public class GetPendingOvertimeApprovalsQueryHandler
    : IRequestHandler<GetPendingOvertimeApprovalsQuery, PaginatedList<AttendanceSummaryDto>>
{
    private readonly IApplicationDbContext _context;
    private readonly IUser _currentUserService;

    public GetPendingOvertimeApprovalsQueryHandler(
        IApplicationDbContext context,
        IUser currentUserService)
    {
        _context = context;
        _currentUserService = currentUserService;
    }

    public async Task<PaginatedList<AttendanceSummaryDto>> Handle(
        GetPendingOvertimeApprovalsQuery request, CancellationToken cancellationToken)
    {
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

        var query = _context.DailyAttendanceSummaries
            .Include(d => d.Persona)
            .Include(d => d.ResolvedShiftTemplate)
            .Where(d => !d.Archived && d.HasPendingOvertimeApproval)
            .AsQueryable();

        // Filter by tenant
        if (currentUser.TenantId != null)
        {
            query = query.Where(d => d.TenantId == currentUser.TenantId);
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

        query = query.OrderByDescending(d => d.WorkDate).ThenBy(d => d.Persona.LastName);

        var totalCount = await query.CountAsync(cancellationToken);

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
