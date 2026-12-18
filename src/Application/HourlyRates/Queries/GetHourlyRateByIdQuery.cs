using CleanArchitecture.Application.Common.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;
using CleanArchitecture.Application.Common.Security;

namespace CleanArchitecture.Application.HourlyRates.Queries;

[Authorize(Roles = "ADMIN,SUPER_ADMIN")]
public class GetHourlyRateByIdQuery : IRequest<HourlyRateDto?>
{
    public Guid HourlyRateId { get; set; }
}

public class GetHourlyRateByIdQueryHandler : IRequestHandler<GetHourlyRateByIdQuery, HourlyRateDto?>
{
    private readonly IApplicationDbContext _context;
    private readonly IUser _currentUserService;
    private readonly IAppLogger _logger;

    public GetHourlyRateByIdQueryHandler(
        IApplicationDbContext context,
        IUser currentUserService,
        IAppLogger logger)
    {
        _context = context;
        _currentUserService = currentUserService;
        _logger = logger;
    }

    public async Task<HourlyRateDto?> Handle(GetHourlyRateByIdQuery request, CancellationToken cancellationToken)
    {
        _logger.LogInformation("Getting hourly rate by ID {HourlyRateId}", typeof(GetHourlyRateByIdQueryHandler), request.HourlyRateId);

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
        var query = _context.HourlyRates
            .Include(h => h.Group)
            .Include(h => h.EmployeeCategory)
            .Include(h => h.Persona)
            .Where(h => h.HourlyRateId == request.HourlyRateId && !h.Archived)
            .AsQueryable();

        // Filter by tenant (unless SUPER_ADMIN)
        if (currentPersona.TenantId != null)
        {
            query = query.Where(h => h.TenantId == currentPersona.TenantId);
        }

        var rate = await query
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
            .FirstOrDefaultAsync(cancellationToken);

        return rate;
    }
}
