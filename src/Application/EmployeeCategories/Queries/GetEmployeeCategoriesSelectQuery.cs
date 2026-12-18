using CleanArchitecture.Application.Common.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Application.EmployeeCategories.Queries;

/// <summary>
/// Query for getting simplified category list for dropdowns/selectors.
/// </summary>
public class GetEmployeeCategoriesSelectQuery : IRequest<List<EmployeeCategorySelectDto>>
{
    public bool OnlyActive { get; set; } = true;
}

public class GetEmployeeCategoriesSelectQueryHandler : IRequestHandler<GetEmployeeCategoriesSelectQuery, List<EmployeeCategorySelectDto>>
{
    private readonly IApplicationDbContext _context;
    private readonly IUser _currentUserService;
    private readonly IAppLogger _logger;

    public GetEmployeeCategoriesSelectQueryHandler(
        IApplicationDbContext context,
        IUser currentUserService,
        IAppLogger logger)
    {
        _context = context;
        _currentUserService = currentUserService;
        _logger = logger;
    }

    public async Task<List<EmployeeCategorySelectDto>> Handle(GetEmployeeCategoriesSelectQuery request, CancellationToken cancellationToken)
    {
        _logger.LogInformation("Getting employee categories for select", typeof(GetEmployeeCategoriesSelectQueryHandler));

        // Get current user's tenant
        var currentUserId = _currentUserService.PersonaId;
        if (string.IsNullOrEmpty(currentUserId) || !Guid.TryParse(currentUserId, out var currentUserGuid))
        {
            return new List<EmployeeCategorySelectDto>();
        }

        var currentPersona = await _context.Personas
            .FirstOrDefaultAsync(p => p.PersonaId == currentUserGuid, cancellationToken);

        if (currentPersona == null)
        {
            return new List<EmployeeCategorySelectDto>();
        }

        // Build query
        var query = _context.EmployeeCategories
            .Where(ec => !ec.Archived)
            .AsQueryable();

        // Filter by tenant (unless SUPER_ADMIN)
        if (currentPersona.TenantId != null)
        {
            query = query.Where(ec => ec.TenantId == currentPersona.TenantId);
        }

        // Filter by active status
        if (request.OnlyActive)
        {
            query = query.Where(ec => ec.IsActive);
        }

        // Order by level then name
        var categories = await query
            .OrderBy(ec => ec.Level)
            .ThenBy(ec => ec.Name)
            .Select(ec => new EmployeeCategorySelectDto
            {
                EmployeeCategoryId = ec.EmployeeCategoryId,
                Name = ec.Name,
                Code = ec.Code,
                Level = ec.Level,
                Color = ec.Color
            })
            .ToListAsync(cancellationToken);

        return categories;
    }
}
