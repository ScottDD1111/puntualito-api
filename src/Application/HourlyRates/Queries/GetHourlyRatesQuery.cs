using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Common.Models;
using CleanArchitecture.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;
using CleanArchitecture.Application.Common.Security;

namespace CleanArchitecture.Application.HourlyRates.Queries;

// Sueldos. El grupo entero se montaba con RequireAuthorization() + RequireFeature(LaborCosts)
// y nada mas, y laborCosts es el UNICO flag que nace prendido en v1: estaba abierto en todos
// los tenants. Ni el movil ni el frontend lo llaman fuera de /admin/tarifas.
[Authorize(Roles = "ADMIN,SUPER_ADMIN")]
public class GetHourlyRatesQuery : IRequest<PaginatedList<HourlyRateDto>>
{
    public int PageNumber { get; set; } = 1;
    public int PageSize { get; set; } = 10;
    public Guid? GroupId { get; set; }
    public Guid? EmployeeCategoryId { get; set; }
    public Guid? PersonaId { get; set; }
    public RateType? RateType { get; set; }
    public bool? IsActive { get; set; }
    public string? ScopeLevel { get; set; }  // TENANT, GROUP, CATEGORY, PERSONA
}

public class GetHourlyRatesQueryHandler : IRequestHandler<GetHourlyRatesQuery, PaginatedList<HourlyRateDto>>
{
    private readonly IApplicationDbContext _context;
    private readonly IUser _currentUserService;
    private readonly IAppLogger _logger;

    public GetHourlyRatesQueryHandler(
        IApplicationDbContext context,
        IUser currentUserService,
        IAppLogger logger)
    {
        _context = context;
        _currentUserService = currentUserService;
        _logger = logger;
    }

    public async Task<PaginatedList<HourlyRateDto>> Handle(GetHourlyRatesQuery request, CancellationToken cancellationToken)
    {
        _logger.LogInformation("Getting hourly rates page {PageNumber}", typeof(GetHourlyRatesQueryHandler), request.PageNumber);

        // Get current user's tenant
        var currentUserId = _currentUserService.PersonaId;
        if (string.IsNullOrEmpty(currentUserId) || !Guid.TryParse(currentUserId, out var currentUserGuid))
        {
            return new PaginatedList<HourlyRateDto>(new List<HourlyRateDto>(), 0, request.PageNumber, request.PageSize);
        }

        var currentPersona = await _context.Personas
            .FirstOrDefaultAsync(p => p.PersonaId == currentUserGuid, cancellationToken);

        if (currentPersona == null)
        {
            return new PaginatedList<HourlyRateDto>(new List<HourlyRateDto>(), 0, request.PageNumber, request.PageSize);
        }

        // Build query
        var query = _context.HourlyRates
            .Include(h => h.Group)
            .Include(h => h.EmployeeCategory)
            .Include(h => h.Persona)
            .Where(h => !h.Archived)
            .AsQueryable();

        // Filter by tenant (unless SUPER_ADMIN)
        if (currentPersona.TenantId != null)
        {
            query = query.Where(h => h.TenantId == currentPersona.TenantId);
        }

        // Filter by GroupId
        if (request.GroupId.HasValue)
        {
            query = query.Where(h => h.GroupId == request.GroupId.Value);
        }

        // Filter by EmployeeCategoryId
        if (request.EmployeeCategoryId.HasValue)
        {
            query = query.Where(h => h.EmployeeCategoryId == request.EmployeeCategoryId.Value);
        }

        // Filter by PersonaId
        if (request.PersonaId.HasValue)
        {
            query = query.Where(h => h.PersonaId == request.PersonaId.Value);
        }

        // Filter by RateType
        if (request.RateType.HasValue)
        {
            query = query.Where(h => h.RateType == request.RateType.Value);
        }

        // Filter by active status
        if (request.IsActive.HasValue)
        {
            query = query.Where(h => h.IsActive == request.IsActive.Value);
        }

        // Filter by scope level
        if (!string.IsNullOrWhiteSpace(request.ScopeLevel))
        {
            query = request.ScopeLevel.ToUpperInvariant() switch
            {
                "TENANT" => query.Where(h => h.GroupId == null && h.EmployeeCategoryId == null && h.PersonaId == null),
                "GROUP" => query.Where(h => h.GroupId != null && h.EmployeeCategoryId == null && h.PersonaId == null),
                "CATEGORY" => query.Where(h => h.EmployeeCategoryId != null && h.PersonaId == null),
                "PERSONA" => query.Where(h => h.PersonaId != null),
                _ => query
            };
        }

        // Order by effective date descending
        query = query.OrderByDescending(h => h.EffectiveFrom);

        // Get total count
        var totalCount = await query.CountAsync(cancellationToken);

        // Get page
        var items = await query
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(h => new HourlyRateDto
            {
                HourlyRateId = h.HourlyRateId,
                TenantId = h.TenantId,
                GroupId = h.GroupId,
                GroupName = h.Group != null ? h.Group.Name : null,
                EmployeeCategoryId = h.EmployeeCategoryId,
                EmployeeCategoryName = h.EmployeeCategory != null ? h.EmployeeCategory.Name : null,
                EmployeeCategoryCode = h.EmployeeCategory != null ? h.EmployeeCategory.Code : null,
                PersonaId = h.PersonaId,
                PersonaFullName = h.Persona != null ? h.Persona.FirstName + " " + h.Persona.LastName : null,
                RateType = h.RateType,
                RatePerHour = h.RatePerHour,
                Currency = h.Currency,
                EffectiveFrom = h.EffectiveFrom,
                EffectiveTo = h.EffectiveTo,
                IsActive = h.IsActive,
                Description = h.Description,
                OvertimeAfterMinutes = h.OvertimeAfterMinutes,
                OvertimeMultiplier = h.OvertimeMultiplier,
                ScopeLevel = h.PersonaId != null ? "PERSONA" :
                            (h.EmployeeCategoryId != null ? "CATEGORY" :
                            (h.GroupId != null ? "GROUP" : "TENANT")),
                Created = h.Created,
                LastModified = h.LastModified
            })
            .ToListAsync(cancellationToken);

        return new PaginatedList<HourlyRateDto>(items, totalCount, request.PageNumber, request.PageSize);
    }
}
