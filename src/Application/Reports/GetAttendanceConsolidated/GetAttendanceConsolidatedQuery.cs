// src/Application/Features/Reports/Queries/GetAttendanceConsolidated/GetAttendanceConsolidatedQuery.cs

using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Reports.Dtos;
using CleanArchitecture.Application.Common.Security;

namespace CleanArchitecture.Application.Features.Reports.Queries.GetAttendanceConsolidated;

// NO lleva DIRECTOR a proposito. Se verifico que ninguna pantalla viva de director llama a
// /reports/*: DirectorReportsPage monta TodaySummaryContent y GroupMetricsContent, que usan
// useAttendanceSummaries. El unico componente que si los usa —DirectorGroupReportContent— no
// esta montado en ninguna ruta.
//
// Y si se revive, el rol DIRECTOR a secas NO alcanza: habria que acotar al grupo que ese
// director tiene asignado, porque si no un director lee el grupo de otro. Eso es logica de
// handler, no un atributo, asi que se decide cuando la pantalla exista de verdad.
[Authorize(Roles = "ADMIN,SUPER_ADMIN")]
public record GetAttendanceConsolidatedQuery(
    DateTime StartDate,
    DateTime EndDate,
    List<Guid>? GroupIds = null,
    Guid? GroupTypeId = null,
    bool IncludeInactive = false
) : IRequest<AttendanceConsolidatedDto>;

public class GetAttendanceConsolidatedQueryHandler
    : IRequestHandler<GetAttendanceConsolidatedQuery, AttendanceConsolidatedDto>
{
    private readonly IApplicationDbContext _context;
    private readonly ITenantContextService _tenantContext;
    private readonly IScheduleResolutionService _scheduleService;

    public GetAttendanceConsolidatedQueryHandler(
        IApplicationDbContext context,
        ITenantContextService tenantContext,
        IScheduleResolutionService scheduleService)
    {
        _context = context;
        _tenantContext = tenantContext;
        _scheduleService = scheduleService;
    }

    public async Task<AttendanceConsolidatedDto> Handle(
        GetAttendanceConsolidatedQuery request,
        CancellationToken cancellationToken)
    {
        // Obtener TenantId del contexto
        var tenantId = _tenantContext.GetTenantId();
        if (!tenantId.HasValue)
        {
            throw new UnauthorizedAccessException("No se pudo determinar el tenant del usuario");
        }

        // 1. Obtener grupos según filtros - FILTRAR POR TENANT
        var groupsQuery = _context.Groups
            .Where(g => g.TenantId == tenantId.Value)
            .AsQueryable();

        if (request.GroupIds != null && request.GroupIds.Any())
        {
            groupsQuery = groupsQuery.Where(g => request.GroupIds.Contains(g.GroupId));
        }

        if (request.GroupTypeId.HasValue)
        {
            groupsQuery = groupsQuery.Where(g => g.GroupTypeDefinitionId == request.GroupTypeId.Value);
        }

        if (!request.IncludeInactive)
        {
            groupsQuery = groupsQuery.Where(g => g.IsActive);
        }

        var groups = await groupsQuery
            .Include(g => g.GroupTypeDefinition)
            .ToListAsync(cancellationToken);

        // Si no hay grupos, retornar reporte vacío
        if (!groups.Any())
        {
            return new AttendanceConsolidatedDto
            {
                Summary = new ConsolidatedSummaryDto
                {
                    TotalGroups = 0,
                    TotalPersons = 0,
                    ScheduledDays = 0,
                    AttendedDays = 0,
                    CompleteDays = 0,
                    AttendanceRate = 0,
                    CompleteMarkRate = 0,
                    DateRange = new DateRangeDto { From = request.StartDate, To = request.EndDate }
                },
                ByGroup = new List<GroupAttendanceDto>(),
                ByDate = new List<DailyConsolidatedDto>()
            };
        }

        var groupIds = groups.Select(g => g.GroupId).ToList();

        // 2. Obtener todas las personas de esos grupos
        var personsQuery = _context.Personas
            .Where(p => p.TenantId == tenantId.Value
                && p.GroupId.HasValue
                && groupIds.Contains(p.GroupId.Value));

        if (!request.IncludeInactive)
        {
            personsQuery = personsQuery.Where(p => p.IsActive);
        }

        var persons = await personsQuery.ToListAsync(cancellationToken);
        var personIds = persons.Select(p => p.PersonaId).ToList();

        // 3. Obtener DailyAttendanceSummary del período
        // Esta es la fuente de verdad: 1 registro por persona-día con info del schedule
        var startDateOnly = DateOnly.FromDateTime(request.StartDate);
        var endDateOnly = DateOnly.FromDateTime(request.EndDate);

        var dailySummaries = await _context.DailyAttendanceSummaries
            .Where(d => d.TenantId == tenantId.Value
                     && personIds.Contains(d.PersonaId)
                     && d.WorkDate >= startDateOnly
                     && d.WorkDate <= endDateOnly)
            .ToListAsync(cancellationToken);

        // 3b. Fill missing person-days: resolve schedule for dates without a summary
        var existingSummaryKeys = new HashSet<(Guid, DateOnly)>(
            dailySummaries.Select(d => (d.PersonaId, d.WorkDate)));

        var currentFillDate = startDateOnly;
        while (currentFillDate <= endDateOnly)
        {
            // Find persons missing a summary for this date
            var missingPersonIds = personIds
                .Where(pid => !existingSummaryKeys.Contains((pid, currentFillDate)))
                .ToList();

            if (missingPersonIds.Any())
            {
                // Batch resolve schedules for all missing persons on this date
                var schedules = await _scheduleService.ResolveSchedulesBatchAsync(
                    missingPersonIds, currentFillDate, cancellationToken);

                foreach (var (personId, schedule) in schedules)
                {
                    if (schedule != null)
                    {
                        // This person was scheduled but has no summary → absent
                        dailySummaries.Add(new Domain.Entities.DailyAttendanceSummary
                        {
                            DailyAttendanceSummaryId = Guid.Empty, // virtual, not persisted
                            PersonaId = personId,
                            TenantId = tenantId.Value,
                            WorkDate = currentFillDate,
                            IsScheduledToWork = true,
                            ActualStartTime = null,
                            ActualEndTime = null,
                            WasAbsent = true,
                            WasOnTime = false,
                            WasLate = false,
                            MinutesWorked = 0,
                            MinutesLate = 0,
                            MinutesEarly = 0,
                            MinutesOvertime = 0,
                        });
                    }
                }
            }

            currentFillDate = currentFillDate.AddDays(1);
        }

        // 4. Calcular métricas por grupo usando schedule
        var byGroupList = new List<GroupAttendanceDto>();

        foreach (var group in groups)
        {
            var groupPersons = persons.Where(p => p.GroupId.HasValue && p.GroupId.Value == group.GroupId).ToList();
            var groupPersonIds = groupPersons.Select(p => p.PersonaId).ToList();
            var groupSummaries = dailySummaries.Where(d => groupPersonIds.Contains(d.PersonaId)).ToList();

            // Esperado: persona-días donde IsScheduledToWork = true
            var scheduledDays = groupSummaries.Count(d => d.IsScheduledToWork);

            // Asistió: persona-días programados donde tiene al menos una marca
            var attendedDays = groupSummaries.Count(d =>
                d.IsScheduledToWork &&
                (d.ActualStartTime.HasValue || d.ActualEndTime.HasValue));

            // Completo: persona-días programados con entrada Y salida
            var completeDays = groupSummaries.Count(d =>
                d.IsScheduledToWork &&
                d.ActualStartTime.HasValue &&
                d.ActualEndTime.HasValue);

            // Calcular tasas
            var attendanceRate = scheduledDays > 0
                ? (attendedDays * 100.0 / scheduledDays)
                : 0;

            var completeMarkRate = scheduledDays > 0
                ? (completeDays * 100.0 / scheduledDays)
                : 0;

            byGroupList.Add(new GroupAttendanceDto
            {
                GroupId = group.GroupId,
                GroupName = group.Name,
                GroupType = group.GroupTypeDefinition?.DisplayName ?? "Sin tipo",
                TotalPersons = groupPersons.Count,
                ScheduledDays = scheduledDays,
                AttendedDays = attendedDays,
                CompleteDays = completeDays,
                AttendanceRate = Math.Round(attendanceRate, 2),
                CompleteMarkRate = Math.Round(completeMarkRate, 2)
            });
        }

        // 5. Calcular evolución diaria
        var byDateList = new List<DailyConsolidatedDto>();
        var currentDate = request.StartDate.Date;

        while (currentDate <= request.EndDate.Date)
        {
            var currentDateOnly = DateOnly.FromDateTime(currentDate);
            var daySummaries = dailySummaries.Where(d => d.WorkDate == currentDateOnly).ToList();

            // Personas programadas para este día
            var scheduledPersons = daySummaries.Count(d => d.IsScheduledToWork);

            // Personas que asistieron
            var attendedPersons = daySummaries.Count(d =>
                d.IsScheduledToWork &&
                (d.ActualStartTime.HasValue || d.ActualEndTime.HasValue));

            // Personas con marcación completa
            var completeMarkPersons = daySummaries.Count(d =>
                d.IsScheduledToWork &&
                d.ActualStartTime.HasValue &&
                d.ActualEndTime.HasValue);

            var dailyRate = scheduledPersons > 0
                ? (attendedPersons * 100.0 / scheduledPersons)
                : 0;

            byDateList.Add(new DailyConsolidatedDto
            {
                Date = currentDate,
                ScheduledPersons = scheduledPersons,
                AttendedPersons = attendedPersons,
                CompleteMarkPersons = completeMarkPersons,
                AttendanceRate = Math.Round(dailyRate, 2)
            });

            currentDate = currentDate.AddDays(1);
        }

        // 6. Calcular resumen general
        var totalScheduledDays = dailySummaries.Count(d => d.IsScheduledToWork);

        var totalAttendedDays = dailySummaries.Count(d =>
            d.IsScheduledToWork &&
            (d.ActualStartTime.HasValue || d.ActualEndTime.HasValue));

        var totalCompleteDays = dailySummaries.Count(d =>
            d.IsScheduledToWork &&
            d.ActualStartTime.HasValue &&
            d.ActualEndTime.HasValue);

        var overallAttendanceRate = totalScheduledDays > 0
            ? (totalAttendedDays * 100.0 / totalScheduledDays)
            : 0;

        var overallCompleteMarkRate = totalScheduledDays > 0
            ? (totalCompleteDays * 100.0 / totalScheduledDays)
            : 0;

        var summary = new ConsolidatedSummaryDto
        {
            TotalGroups = groups.Count,
            TotalPersons = persons.Count,
            ScheduledDays = totalScheduledDays,
            AttendedDays = totalAttendedDays,
            CompleteDays = totalCompleteDays,
            AttendanceRate = Math.Round(overallAttendanceRate, 2),
            CompleteMarkRate = Math.Round(overallCompleteMarkRate, 2),
            DateRange = new DateRangeDto
            {
                From = request.StartDate,
                To = request.EndDate
            }
        };

        // 7. Retornar resultado
        return new AttendanceConsolidatedDto
        {
            Summary = summary,
            ByGroup = byGroupList.OrderByDescending(g => g.AttendanceRate).ToList(),
            ByDate = byDateList
        };
    }
}
