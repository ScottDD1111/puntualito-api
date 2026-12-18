using CleanArchitecture.Application.Common.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Application.EmployeeCategories.Queries;

public class GetEmployeeCategoryByIdQuery : IRequest<EmployeeCategoryDto?>
{
    public Guid EmployeeCategoryId { get; set; }
}

public class GetEmployeeCategoryByIdQueryHandler : IRequestHandler<GetEmployeeCategoryByIdQuery, EmployeeCategoryDto?>
{
    private readonly IApplicationDbContext _context;
    private readonly IUser _currentUserService;
    private readonly IAppLogger _logger;

    public GetEmployeeCategoryByIdQueryHandler(
        IApplicationDbContext context,
        IUser currentUserService,
        IAppLogger logger)
    {
        _context = context;
        _currentUserService = currentUserService;
        _logger = logger;
    }

    public async Task<EmployeeCategoryDto?> Handle(GetEmployeeCategoryByIdQuery request, CancellationToken cancellationToken)
    {
        _logger.LogInformation("Getting employee category by id: {EmployeeCategoryId}",
            typeof(GetEmployeeCategoryByIdQueryHandler), request.EmployeeCategoryId);

        // Get current user's tenant
        var currentUserId = _currentUserService.PersonaId;
        if (string.IsNullOrEmpty(currentUserId) || !Guid.TryParse(currentUserId, out var currentUserGuid))
        {
            return null;
        }

        var currentPersona = await _context.Personas
            .FirstOrDefaultAsync(p => p.PersonaId == currentUserGuid, cancellationToken);

        if (currentPersona == null)
        {
            return null;
        }

        // Build query
        var query = _context.EmployeeCategories
            .Include(ec => ec.Personas.Where(p => !p.Archived))
            .Include(ec => ec.HourlyRates.Where(hr => !hr.Archived))
            .Where(ec => ec.EmployeeCategoryId == request.EmployeeCategoryId && !ec.Archived);

        // Filter by tenant (unless SUPER_ADMIN)
        if (currentPersona.TenantId != null)
        {
            query = query.Where(ec => ec.TenantId == currentPersona.TenantId);
        }

        var category = await query.FirstOrDefaultAsync(cancellationToken);

        if (category == null)
        {
            return null;
        }

        return new EmployeeCategoryDto
        {
            EmployeeCategoryId = category.EmployeeCategoryId,
            TenantId = category.TenantId,
            Name = category.Name,
            Code = category.Code,
            Description = category.Description,
            Level = category.Level,
            Color = category.Color,
            IsActive = category.IsActive,
            PersonasCount = category.Personas.Count,
            HourlyRatesCount = category.HourlyRates.Count,
            Created = category.Created,
            LastModified = category.LastModified
        };
    }
}
