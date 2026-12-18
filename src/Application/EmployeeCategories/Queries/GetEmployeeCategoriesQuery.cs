using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Common.Models;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Application.EmployeeCategories.Queries;

public class GetEmployeeCategoriesQuery : IRequest<PaginatedList<EmployeeCategoryDto>>
{
    public int PageNumber { get; set; } = 1;
    public int PageSize { get; set; } = 50;
    public bool? IsActive { get; set; }
    public string? SearchTerm { get; set; }
}

public class GetEmployeeCategoriesQueryHandler : IRequestHandler<GetEmployeeCategoriesQuery, PaginatedList<EmployeeCategoryDto>>
{
    private readonly IApplicationDbContext _context;
    private readonly IUser _currentUserService;
    private readonly IAppLogger _logger;

    public GetEmployeeCategoriesQueryHandler(
        IApplicationDbContext context,
        IUser currentUserService,
        IAppLogger logger)
    {
        _context = context;
        _currentUserService = currentUserService;
        _logger = logger;
    }

    public async Task<PaginatedList<EmployeeCategoryDto>> Handle(GetEmployeeCategoriesQuery request, CancellationToken cancellationToken)
    {
        _logger.LogInformation("Getting employee categories page {PageNumber}", typeof(GetEmployeeCategoriesQueryHandler), request.PageNumber);

        // Get current user's tenant
        var currentUserId = _currentUserService.PersonaId;
        if (string.IsNullOrEmpty(currentUserId) || !Guid.TryParse(currentUserId, out var currentUserGuid))
        {
            return new PaginatedList<EmployeeCategoryDto>(new List<EmployeeCategoryDto>(), 0, request.PageNumber, request.PageSize);
        }

        var currentPersona = await _context.Personas
            .FirstOrDefaultAsync(p => p.PersonaId == currentUserGuid, cancellationToken);

        if (currentPersona == null)
        {
            return new PaginatedList<EmployeeCategoryDto>(new List<EmployeeCategoryDto>(), 0, request.PageNumber, request.PageSize);
        }

        // Build query
        var query = _context.EmployeeCategories
            .Include(ec => ec.Personas.Where(p => !p.Archived))
            .Include(ec => ec.HourlyRates.Where(hr => !hr.Archived))
            .Where(ec => !ec.Archived)
            .AsQueryable();

        // Filter by tenant (unless SUPER_ADMIN)
        if (currentPersona.TenantId != null)
        {
            query = query.Where(ec => ec.TenantId == currentPersona.TenantId);
        }

        // Filter by active status
        if (request.IsActive.HasValue)
        {
            query = query.Where(ec => ec.IsActive == request.IsActive.Value);
        }

        // Filter by search term
        if (!string.IsNullOrWhiteSpace(request.SearchTerm))
        {
            var term = request.SearchTerm.Trim().ToLower();
            query = query.Where(ec => ec.Name.ToLower().Contains(term) ||
                                     ec.Code.ToLower().Contains(term) ||
                                     (ec.Description != null && ec.Description.ToLower().Contains(term)));
        }

        // Order by level then name
        query = query.OrderBy(ec => ec.Level).ThenBy(ec => ec.Name);

        // Get total count
        var totalCount = await query.CountAsync(cancellationToken);

        // Get page
        var items = await query
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(ec => new EmployeeCategoryDto
            {
                EmployeeCategoryId = ec.EmployeeCategoryId,
                TenantId = ec.TenantId,
                Name = ec.Name,
                Code = ec.Code,
                Description = ec.Description,
                Level = ec.Level,
                Color = ec.Color,
                IsActive = ec.IsActive,
                PersonasCount = ec.Personas.Count,
                HourlyRatesCount = ec.HourlyRates.Count,
                Created = ec.Created,
                LastModified = ec.LastModified
            })
            .ToListAsync(cancellationToken);

        return new PaginatedList<EmployeeCategoryDto>(items, totalCount, request.PageNumber, request.PageSize);
    }
}
