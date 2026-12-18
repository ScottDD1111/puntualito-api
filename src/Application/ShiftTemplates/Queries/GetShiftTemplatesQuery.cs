using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Common.Models;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Application.ShiftTemplates.Queries;

public class GetShiftTemplatesQuery : IRequest<PaginatedList<ShiftTemplateDto>>
{
    public int PageNumber { get; set; } = 1;
    public int PageSize { get; set; } = 10;
    public bool? IsActive { get; set; }
    public string? Search { get; set; }
}

public class GetShiftTemplatesQueryHandler : IRequestHandler<GetShiftTemplatesQuery, PaginatedList<ShiftTemplateDto>>
{
    private readonly IApplicationDbContext _context;
    private readonly IUser _currentUserService;
    private readonly IAppLogger _logger;

    public GetShiftTemplatesQueryHandler(
        IApplicationDbContext context,
        IUser currentUserService,
        IAppLogger logger)
    {
        _context = context;
        _currentUserService = currentUserService;
        _logger = logger;
    }

    public async Task<PaginatedList<ShiftTemplateDto>> Handle(GetShiftTemplatesQuery request, CancellationToken cancellationToken)
    {
        _logger.LogInformation("Getting shift templates page {PageNumber}", typeof(GetShiftTemplatesQueryHandler), request.PageNumber);

        // Get current user's tenant
        var currentUserId = _currentUserService.PersonaId;
        if (string.IsNullOrEmpty(currentUserId) || !Guid.TryParse(currentUserId, out var currentUserGuid))
        {
            return new PaginatedList<ShiftTemplateDto>(new List<ShiftTemplateDto>(), 0, request.PageNumber, request.PageSize);
        }

        var currentPersona = await _context.Personas
            .FirstOrDefaultAsync(p => p.PersonaId == currentUserGuid, cancellationToken);

        if (currentPersona == null)
        {
            return new PaginatedList<ShiftTemplateDto>(new List<ShiftTemplateDto>(), 0, request.PageNumber, request.PageSize);
        }

        // Build query
        var query = _context.ShiftTemplates
            .Where(s => !s.Archived)
            .AsQueryable();

        // Filter by tenant (unless SUPER_ADMIN)
        if (currentPersona.TenantId != null)
        {
            query = query.Where(s => s.TenantId == currentPersona.TenantId);
        }

        // Filter by active status
        if (request.IsActive.HasValue)
        {
            query = query.Where(s => s.IsActive == request.IsActive.Value);
        }

        // Search filter
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var searchLower = request.Search.ToLower();
            query = query.Where(s => s.Name.ToLower().Contains(searchLower) ||
                                    s.Code.ToLower().Contains(searchLower));
        }

        // Order by name
        query = query.OrderBy(s => s.Name);

        // Get total count
        var totalCount = await query.CountAsync(cancellationToken);

        // Get page
        var items = await query
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(s => new ShiftTemplateDto
            {
                ShiftTemplateId = s.ShiftTemplateId,
                TenantId = s.TenantId,
                Name = s.Name,
                Code = s.Code,
                StartTime = s.StartTime,
                EndTime = s.EndTime,
                ExitToleranceMinutes = s.ExitToleranceMinutes,
                EntryToleranceMinutes = s.EntryToleranceMinutes,
                BreakMinutes = s.BreakMinutes,
                IsFlexible = s.IsFlexible,
                MinHoursRequired = s.MinHoursRequired,
                RateMultiplier = s.RateMultiplier,
                IsActive = s.IsActive,
                Color = s.Color,
                Description = s.Description,
                Created = s.Created,
                LastModified = s.LastModified
            })
            .ToListAsync(cancellationToken);

        return new PaginatedList<ShiftTemplateDto>(items, totalCount, request.PageNumber, request.PageSize);
    }
}
