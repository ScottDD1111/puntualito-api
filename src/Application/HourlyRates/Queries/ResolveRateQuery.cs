using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Common.Seguridad;
using CleanArchitecture.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;
using CleanArchitecture.Application.Common.Security;

namespace CleanArchitecture.Application.HourlyRates.Queries;

// Toma el personaId de la ruta: un WORKER preguntaba cuanto gana un companero. Se verifico
// que el movil NO lo llama, asi que exigir ADMIN no rompe ninguna pantalla del empleado.
[Authorize(Roles = "ADMIN,SUPER_ADMIN")]
public class ResolveRateQuery : IRequest<ResolvedHourlyRateDto?>
{
    public Guid PersonaId { get; set; }
    public DateOnly? WorkDate { get; set; }
    public RateType RateType { get; set; } = RateType.Regular;
}

public class ResolveRateQueryHandler : IRequestHandler<ResolveRateQuery, ResolvedHourlyRateDto?>
{
    private readonly IApplicationDbContext _context;
    private readonly IUser _currentUserService;
    private readonly IAppLogger _logger;
    private readonly ITenantContextService _tenantContext;
    private readonly IRolePermissionService _roles;

    public ResolveRateQueryHandler(
        IApplicationDbContext context,
        IUser currentUserService,
        IAppLogger logger,
        ITenantContextService tenantContext,
        IRolePermissionService roles)
    {
        _context = context;
        _currentUserService = currentUserService;
        _logger = logger;
        _tenantContext = tenantContext;
        _roles = roles;
    }

    public async Task<ResolvedHourlyRateDto?> Handle(ResolveRateQuery request, CancellationToken cancellationToken)
    {
        _logger.LogInformation("Resolving rate for Persona {PersonaId}", typeof(ResolveRateQueryHandler), request.PersonaId);

        var workDate = request.WorkDate ?? DateOnly.FromDateTime(DateTime.Today);

        // El sueldo es de lo mas sensible que hay aca. Esta consulta tomaba el TenantId de la
        // persona CONSULTADA y con eso resolvia la jerarquia de tarifas: cualquiera con un token
        // valido podia leer la tarifa horaria de un empleado de otra empresa. Verificado en vivo.
        var alcance = await AlcanceDeEmpresa.DeQuienPreguntaAsync(_currentUserService, _tenantContext, _roles);

        // Get persona to know TenantId, GroupId, and EmployeeCategoryId
        var persona = await _context.Personas
            .Where(p => p.PersonaId == request.PersonaId
                        && (alcance == null || p.TenantId == alcance))
            .Select(p => new { p.TenantId, p.GroupId, p.EmployeeCategoryId })
            .FirstOrDefaultAsync(cancellationToken);

        if (persona?.TenantId == null)
            return null;

        // 1. Try Persona-specific rate (highest priority)
        var personaRate = await _context.HourlyRates
            .Where(r => r.PersonaId == request.PersonaId
                && r.RateType == request.RateType
                && r.IsActive
                && !r.Archived
                && r.EffectiveFrom <= workDate
                && (r.EffectiveTo == null || r.EffectiveTo >= workDate))
            .OrderByDescending(r => r.EffectiveFrom)
            .FirstOrDefaultAsync(cancellationToken);

        if (personaRate != null)
        {
            return new ResolvedHourlyRateDto
            {
                RatePerHour = personaRate.RatePerHour,
                Currency = personaRate.Currency,
                RateType = personaRate.RateType,
                ResolvedFrom = "PERSONA",
                SourceRateId = personaRate.HourlyRateId
            };
        }

        // 2. Try EmployeeCategory-level rate (second priority)
        if (persona.EmployeeCategoryId.HasValue)
        {
            var categoryRate = await _context.HourlyRates
                .Where(r => r.EmployeeCategoryId == persona.EmployeeCategoryId
                    && r.GroupId == null  // Must be category-level only
                    && r.PersonaId == null  // Must be category-level only
                    && r.RateType == request.RateType
                    && r.IsActive
                    && !r.Archived
                    && r.EffectiveFrom <= workDate
                    && (r.EffectiveTo == null || r.EffectiveTo >= workDate))
                .OrderByDescending(r => r.EffectiveFrom)
                .FirstOrDefaultAsync(cancellationToken);

            if (categoryRate != null)
            {
                return new ResolvedHourlyRateDto
                {
                    RatePerHour = categoryRate.RatePerHour,
                    Currency = categoryRate.Currency,
                    RateType = categoryRate.RateType,
                    ResolvedFrom = "CATEGORY",
                    SourceRateId = categoryRate.HourlyRateId
                };
            }
        }

        // 3. Try Group-level rate (third priority)
        if (persona.GroupId.HasValue)
        {
            var groupRate = await _context.HourlyRates
                .Where(r => r.GroupId == persona.GroupId
                    && r.EmployeeCategoryId == null  // Must be group-level only
                    && r.PersonaId == null  // Must be group-level only
                    && r.RateType == request.RateType
                    && r.IsActive
                    && !r.Archived
                    && r.EffectiveFrom <= workDate
                    && (r.EffectiveTo == null || r.EffectiveTo >= workDate))
                .OrderByDescending(r => r.EffectiveFrom)
                .FirstOrDefaultAsync(cancellationToken);

            if (groupRate != null)
            {
                return new ResolvedHourlyRateDto
                {
                    RatePerHour = groupRate.RatePerHour,
                    Currency = groupRate.Currency,
                    RateType = groupRate.RateType,
                    ResolvedFrom = "GROUP",
                    SourceRateId = groupRate.HourlyRateId
                };
            }
        }

        // 4. Fallback to Tenant default (lowest priority)
        var tenantRate = await _context.HourlyRates
            .Where(r => r.TenantId == persona.TenantId
                && r.GroupId == null
                && r.EmployeeCategoryId == null
                && r.PersonaId == null
                && r.RateType == request.RateType
                && r.IsActive
                && !r.Archived
                && r.EffectiveFrom <= workDate
                && (r.EffectiveTo == null || r.EffectiveTo >= workDate))
            .OrderByDescending(r => r.EffectiveFrom)
            .FirstOrDefaultAsync(cancellationToken);

        if (tenantRate != null)
        {
            return new ResolvedHourlyRateDto
            {
                RatePerHour = tenantRate.RatePerHour,
                Currency = tenantRate.Currency,
                RateType = tenantRate.RateType,
                ResolvedFrom = "TENANT",
                SourceRateId = tenantRate.HourlyRateId
            };
        }

        return null; // No rate configured
    }
}
