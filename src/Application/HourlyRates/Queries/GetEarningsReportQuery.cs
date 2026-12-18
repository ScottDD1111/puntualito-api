using CleanArchitecture.Application.Common.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;
using CleanArchitecture.Application.Common.Security;

namespace CleanArchitecture.Application.HourlyRates.Queries;

[Authorize(Roles = "ADMIN,SUPER_ADMIN")]
public class GetEarningsReportQuery : IRequest<EarningsReportDto?>
{
    public Guid? PersonaId { get; set; }
    public Guid? GroupId { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
}

public class EarningsReportDto
{
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public Guid? GroupId { get; set; }
    public string? GroupName { get; set; }
    public string Currency { get; set; } = "ARS";
    public decimal TotalEarnings { get; set; }
    public EarningsSummaryDto Summary { get; set; } = new();
    public List<PersonEarningsDto> PersonaEarnings { get; set; } = new();
}

public class EarningsSummaryDto
{
    public int TotalPersons { get; set; }
    public int TotalMinutesWorked { get; set; }
    public decimal TotalHoursWorked => Math.Round(TotalMinutesWorked / 60m, 2);
    public int TotalOvertimeMinutes { get; set; }
    public decimal TotalOvertimeHours => Math.Round(TotalOvertimeMinutes / 60m, 2);
    public decimal TotalRegularEarnings { get; set; }
    public decimal TotalOvertimeEarnings { get; set; }
    public decimal GrandTotalEarnings { get; set; }
}

public class PersonEarningsDto
{
    public Guid PersonaId { get; set; }
    public string PersonaName { get; set; } = string.Empty;
    public string? EmployeeNumber { get; set; }
    public string? GroupName { get; set; }
    public int DaysWorked { get; set; }
    public int TotalMinutesWorked { get; set; }
    public decimal TotalHoursWorked => Math.Round(TotalMinutesWorked / 60m, 2);
    public int OvertimeMinutes { get; set; }
    public decimal OvertimeHours => Math.Round(OvertimeMinutes / 60m, 2);
    public decimal RatePerHour { get; set; }
    public decimal ShiftRateMultiplier { get; set; } = 1.0m;
    public decimal EffectiveRegularRate { get; set; }
    public decimal EffectiveOvertimeRate { get; set; }
    public string Currency { get; set; } = "ARS";
    public string? RateSource { get; set; }
    public string? RateSourceName { get; set; }
    public string? EmployeeCategoryName { get; set; }
    public decimal RegularEarnings { get; set; }
    public decimal OvertimeEarnings { get; set; }
    public decimal TotalEarnings { get; set; }
}

public class GetEarningsReportQueryHandler : IRequestHandler<GetEarningsReportQuery, EarningsReportDto?>
{
    private readonly IApplicationDbContext _context;
    private readonly IUser _currentUserService;
    private readonly IEarningsCalculationService _earningsService;
    private readonly IAppLogger _logger;

    public GetEarningsReportQueryHandler(
        IApplicationDbContext context,
        IUser currentUserService,
        IEarningsCalculationService earningsService,
        IAppLogger logger)
    {
        _context = context;
        _currentUserService = currentUserService;
        _earningsService = earningsService;
        _logger = logger;
    }

    public async Task<EarningsReportDto?> Handle(GetEarningsReportQuery request, CancellationToken cancellationToken)
    {
        _logger.LogInformation("Getting earnings report from {StartDate} to {EndDate}",
            typeof(GetEarningsReportQueryHandler), request.StartDate, request.EndDate);

        // Validate date range (max 3 months)
        var daysDiff = request.EndDate.DayNumber - request.StartDate.DayNumber;
        if (daysDiff > 93)
        {
            _logger.LogWarning("Date range exceeds 3 months", typeof(GetEarningsReportQueryHandler));
            return null;
        }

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

        // Build query for personas
        var personasQuery = _context.Personas
            .Include(p => p.Group)
            .Include(p => p.EmployeeCategory)
            .Where(p => !p.Archived && p.IsActive);

        // Filter by tenant
        if (currentPersona.TenantId != null)
        {
            personasQuery = personasQuery.Where(p => p.TenantId == currentPersona.TenantId);
        }

        // Filter by specific persona
        if (request.PersonaId.HasValue)
        {
            personasQuery = personasQuery.Where(p => p.PersonaId == request.PersonaId.Value);
        }

        // Filter by group
        if (request.GroupId.HasValue)
        {
            personasQuery = personasQuery.Where(p => p.GroupId == request.GroupId.Value);
        }

        var personas = await personasQuery.ToListAsync(cancellationToken);

        if (!personas.Any())
        {
            return new EarningsReportDto
            {
                StartDate = request.StartDate,
                EndDate = request.EndDate
            };
        }

        var personsEarnings = new List<PersonEarningsDto>();
        var summary = new EarningsSummaryDto();
        string currency = "ARS";

        foreach (var persona in personas)
        {
            var periodEarnings = await _earningsService.CalculatePeriodEarningsAsync(
                persona.PersonaId,
                request.StartDate,
                request.EndDate,
                cancellationToken);

            var resolvedRate = await _earningsService.ResolveRateAsync(
                persona.PersonaId,
                request.EndDate,
                cancellationToken: cancellationToken);

            var daysWorked = periodEarnings.DailyBreakdown.Count(d => d.MinutesWorked > 0);

            if (daysWorked > 0 || resolvedRate != null)
            {
                var personaCurrency = resolvedRate?.Currency ?? "ARS";

                // Get the most recent daily summary to extract shift multiplier info
                var latestSummary = await _context.DailyAttendanceSummaries
                    .Where(d => d.PersonaId == persona.PersonaId
                        && d.WorkDate >= request.StartDate
                        && d.WorkDate <= request.EndDate
                        && d.MinutesWorked > 0)
                    .OrderByDescending(d => d.WorkDate)
                    .FirstOrDefaultAsync(cancellationToken);

                decimal shiftMultiplier = latestSummary?.SnapshotRateMultiplier ?? 1.0m;

                var baseRate = resolvedRate?.RatePerHour ?? 0;
                var effectiveRegRate = baseRate * shiftMultiplier;

                personsEarnings.Add(new PersonEarningsDto
                {
                    PersonaId = persona.PersonaId,
                    PersonaName = $"{persona.FirstName} {persona.LastName}",
                    EmployeeNumber = persona.EmployeeNumber,
                    GroupName = persona.Group?.Name,
                    DaysWorked = daysWorked,
                    TotalMinutesWorked = periodEarnings.TotalMinutesWorked,
                    OvertimeMinutes = periodEarnings.TotalOvertimeMinutes,
                    RatePerHour = baseRate,
                    ShiftRateMultiplier = shiftMultiplier,
                    EffectiveRegularRate = effectiveRegRate,
                    EffectiveOvertimeRate = periodEarnings.TotalOvertimeMinutes > 0 && periodEarnings.TotalMinutesWorked > 0
                        ? Math.Round(periodEarnings.TotalOvertimeEarnings / (periodEarnings.TotalOvertimeMinutes / 60m), 2)
                        : 0,
                    Currency = personaCurrency,
                    RateSource = resolvedRate?.ResolvedFrom,
                    RateSourceName = resolvedRate?.ResolvedFrom switch
                    {
                        "Category" => persona.EmployeeCategory?.Name,
                        "Group" => persona.Group?.Name,
                        "Persona" => $"{persona.FirstName} {persona.LastName}",
                        "Tenant" => "Default",
                        _ => null
                    },
                    EmployeeCategoryName = persona.EmployeeCategory?.Name,
                    RegularEarnings = periodEarnings.TotalRegularEarnings,
                    OvertimeEarnings = periodEarnings.TotalOvertimeEarnings,
                    TotalEarnings = periodEarnings.GrandTotalEarnings
                });

                summary.TotalMinutesWorked += periodEarnings.TotalMinutesWorked;
                summary.TotalOvertimeMinutes += periodEarnings.TotalOvertimeMinutes;
                summary.TotalRegularEarnings += periodEarnings.TotalRegularEarnings;
                summary.TotalOvertimeEarnings += periodEarnings.TotalOvertimeEarnings;
                summary.GrandTotalEarnings += periodEarnings.GrandTotalEarnings;

                if (!string.IsNullOrEmpty(periodEarnings.Currency))
                {
                    currency = periodEarnings.Currency;
                }
            }
        }

        summary.TotalPersons = personsEarnings.Count(p => p.DaysWorked > 0);

        // Get group name if filtered by group
        string? groupName = null;
        if (request.GroupId.HasValue)
        {
            var group = await _context.Groups
                .FirstOrDefaultAsync(g => g.GroupId == request.GroupId.Value, cancellationToken);
            groupName = group?.Name;
        }

        return new EarningsReportDto
        {
            StartDate = request.StartDate,
            EndDate = request.EndDate,
            GroupId = request.GroupId,
            GroupName = groupName,
            Currency = currency,
            TotalEarnings = summary.GrandTotalEarnings,
            Summary = summary,
            PersonaEarnings = personsEarnings.OrderBy(p => p.PersonaName).ToList()
        };
    }
}
