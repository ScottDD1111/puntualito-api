// src/Application/Features/Reports/Queries/GetGroupDetail/GetGroupDetailQuery.cs

using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Common.Seguridad;
using CleanArchitecture.Application.Reports.Dtos.GroupDetailsDto;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Enums;
using CleanArchitecture.Application.Common.Security;

namespace CleanArchitecture.Application.Features.Reports.Queries.GetGroupDetail;

// Es el que usa el modulo director (llama a reports/group).
// NO lleva DIRECTOR a proposito. Se verifico que ninguna pantalla viva de director llama a
// /reports/*: DirectorReportsPage monta TodaySummaryContent y GroupMetricsContent, que usan
// useAttendanceSummaries. El unico componente que si los usa —DirectorGroupReportContent— no
// esta montado en ninguna ruta.
//
// Y si se revive, el rol DIRECTOR a secas NO alcanza: habria que acotar al grupo que ese
// director tiene asignado, porque si no un director lee el grupo de otro. Eso es logica de
// handler, no un atributo, asi que se decide cuando la pantalla exista de verdad.
[Authorize(Roles = "ADMIN,SUPER_ADMIN")]
public record GetGroupDetailQuery(
    Guid GroupId,
    DateTime StartDate,
    DateTime EndDate,
    bool IncludeRawAttendances = false  // Por defecto NO incluir el detalle raw
) : IRequest<GroupDetailDto>;

public class GetGroupDetailQueryHandler : IRequestHandler<GetGroupDetailQuery, GroupDetailDto>
{
    private readonly IApplicationDbContext _context;
    private readonly IDailyAttendanceService _dailyAttendanceService;
    private readonly ITenantContextService _tenantContext;
    private readonly IUser _currentUser;
    private readonly IRolePermissionService _roles;

    public GetGroupDetailQueryHandler(
        IApplicationDbContext context,
        IDailyAttendanceService dailyAttendanceService,
        ITenantContextService tenantContext,
        IUser currentUser,
        IRolePermissionService roles)
    {
        _context = context;
        _dailyAttendanceService = dailyAttendanceService;
        _tenantContext = tenantContext;
        _currentUser = currentUser;
        _roles = roles;
    }

    public async Task<GroupDetailDto> Handle(GetGroupDetailQuery request, CancellationToken cancellationToken)
    {
        // 1. Validar rango no mayor a 3 meses
        var diffMonths = ((request.EndDate.Year - request.StartDate.Year) * 12) +
                        request.EndDate.Month - request.StartDate.Month;

        if (diffMonths > 3)
        {
            throw new ArgumentException("El rango de fechas no puede ser mayor a 3 meses");
        }

        // null = SUPER_ADMIN; para el resto, su empresa. Ver AlcanceDeEmpresa.cs.
        var alcance = await AlcanceDeEmpresa.DeQuienPreguntaAsync(_currentUser, _tenantContext, _roles);

        // 2. Validar que el grupo existe EN SU EMPRESA
        var group = await _context.Groups
            .FirstOrDefaultAsync(
                g => g.GroupId == request.GroupId
                     && (alcance == null || g.TenantId == alcance),
                cancellationToken);

        if (group == null)
        {
            throw new NotFoundException(nameof(Group), request.GroupId.ToString());
        }

        // 3. Obtener personas del grupo
        var persons = await _context.Personas
            .Where(p => p.GroupId.HasValue && p.GroupId.Value == request.GroupId && p.IsActive
                        && (alcance == null || p.TenantId == alcance))
            .OrderBy(p => p.LastName)
            .ThenBy(p => p.FirstName)
            .ToListAsync(cancellationToken);

        var personIds = persons.Select(p => p.PersonaId).ToList();
        var totalDaysInRange = (request.EndDate.Date - request.StartDate.Date).Days + 1;

        // 4. Generar DailyAttendanceSummary faltantes para el rango
        var startDateOnly = DateOnly.FromDateTime(request.StartDate);
        var endDateOnly = DateOnly.FromDateTime(request.EndDate);

        var existingSummaryKeys = await _context.DailyAttendanceSummaries
            .Where(d => personIds.Contains(d.PersonaId)
                     && d.WorkDate >= startDateOnly
                     && d.WorkDate <= endDateOnly)
            .Select(d => new { d.PersonaId, d.WorkDate })
            .ToListAsync(cancellationToken);

        var existingSet = new HashSet<(Guid, DateOnly)>(
            existingSummaryKeys.Select(k => (k.PersonaId, k.WorkDate)));

        // Solo generar hasta hoy (no futuro)
        var today = DateOnly.FromDateTime(DateTime.Today);
        var effectiveEnd = endDateOnly > today ? today : endDateOnly;

        foreach (var personId in personIds)
        {
            var currentDate = startDateOnly;
            while (currentDate <= effectiveEnd)
            {
                if (!existingSet.Contains((personId, currentDate)))
                {
                    await _dailyAttendanceService.RecalculateSummaryAsync(
                        personId, currentDate, cancellationToken);
                }
                currentDate = currentDate.AddDays(1);
            }
        }

        // 5. Obtener DailyAttendanceSummary (fuente de verdad, ahora completos)
        var dailySummaries = await _context.DailyAttendanceSummaries
            .Where(d => personIds.Contains(d.PersonaId)
                     && d.WorkDate >= startDateOnly
                     && d.WorkDate <= endDateOnly)
            .ToListAsync(cancellationToken);

        // 6. Calcular métricas generales
        var totalScheduledDays = dailySummaries.Count(d => d.IsScheduledToWork);
        var totalAttendedDays = dailySummaries.Count(d =>
            d.IsScheduledToWork &&
            (d.ActualStartTime.HasValue || d.ActualEndTime.HasValue));

        var personsWhoAttended = dailySummaries
            .Where(d => d.ActualStartTime.HasValue || d.ActualEndTime.HasValue)
            .Select(d => d.PersonaId)
            .Distinct()
            .Count();

        var attendanceRate = totalScheduledDays > 0
            ? (decimal)totalAttendedDays / totalScheduledDays * 100
            : 0;

        // 7. Generar matriz de asistencia por persona
        var attendanceMatrix = new List<PersonAttendanceMatrixDto>();

        foreach (var person in persons)
        {
            var personSummaries = dailySummaries
                .Where(d => d.PersonaId == person.PersonaId)
                .ToList();

            var personScheduledDays = personSummaries.Count(d => d.IsScheduledToWork);
            var personAttendedDays = personSummaries.Count(d =>
                d.IsScheduledToWork &&
                (d.ActualStartTime.HasValue || d.ActualEndTime.HasValue));

            var personRate = personScheduledDays > 0
                ? (decimal)personAttendedDays / personScheduledDays * 100
                : 0;

            // Generar estado diario
            var dailyStatus = new List<DayStatusDto>();
            var currentDate = startDateOnly;

            while (currentDate <= endDateOnly)
            {
                var daySummary = personSummaries.FirstOrDefault(d => d.WorkDate == currentDate);

                var status = "not-scheduled";
                if (daySummary != null)
                {
                    if (!daySummary.IsScheduledToWork)
                    {
                        status = "not-scheduled";
                    }
                    else if (daySummary.ActualStartTime.HasValue && daySummary.ActualEndTime.HasValue)
                    {
                        status = "complete";
                    }
                    else if (daySummary.ActualStartTime.HasValue || daySummary.ActualEndTime.HasValue)
                    {
                        status = "partial";
                    }
                    else
                    {
                        status = "absent";
                    }
                }

                dailyStatus.Add(new DayStatusDto
                {
                    Date = currentDate,
                    IsScheduled = daySummary?.IsScheduledToWork ?? false,
                    HasCheckIn = daySummary?.ActualStartTime.HasValue ?? false,
                    HasCheckOut = daySummary?.ActualEndTime.HasValue ?? false,
                    CheckInTime = daySummary?.ActualStartTime,
                    CheckOutTime = daySummary?.ActualEndTime,
                    Status = status
                });

                currentDate = currentDate.AddDays(1);
            }

            attendanceMatrix.Add(new PersonAttendanceMatrixDto
            {
                PersonId = person.PersonaId,
                FullName = $"{person.FirstName} {person.LastName}".Trim(),
                DocumentNumber = person.DocumentNumber ?? string.Empty,
                ScheduledDays = personScheduledDays,
                AttendedDays = personAttendedDays,
                AttendanceRate = Math.Round(personRate, 1),
                DailyStatus = dailyStatus
            });
        }

        // Ordenar: primero por % asistencia descendente
        attendanceMatrix = attendanceMatrix
            .OrderByDescending(p => p.AttendanceRate)
            .ToList();

        // 8. Obtener registros raw SOLO si se solicita
        List<AttendanceRecordDto>? rawAttendances = null;

        if (request.IncludeRawAttendances)
        {
            var validStatuses = new[] { AttendanceStatus.Synced, AttendanceStatus.Approved };
            var startOfDay = request.StartDate.Date;
            var endOfDay = request.EndDate.Date.AddDays(1);

            var attendances = await _context.Attendances
                .Where(a => personIds.Contains(a.PersonaId) &&
                           a.Timestamp >= startOfDay &&
                           a.Timestamp < endOfDay &&
                           validStatuses.Contains(a.Status))
                .OrderByDescending(a => a.Timestamp)
                .ToListAsync(cancellationToken);

            rawAttendances = attendances.Select(a =>
            {
                var person = persons.FirstOrDefault(p => p.PersonaId == a.PersonaId);
                return new AttendanceRecordDto
                {
                    AttendanceId = a.AttendanceId,
                    Date = DateOnly.FromDateTime(a.Timestamp),
                    Time = TimeOnly.FromDateTime(a.Timestamp),
                    PersonId = a.PersonaId,
                    PersonFullName = person != null ? $"{person.FirstName} {person.LastName}".Trim() : "Desconocido",
                    Method = a.AuthenticationMethod.ToString(),
                    AttendanceType = a.AttendanceType.ToString()
                };
            }).ToList();
        }

        // 9. Construir respuesta simplificada
        return new GroupDetailDto
        {
            Group = new GroupInfoDto
            {
                GroupId = group.GroupId,
                GroupName = group.Name,
                StartDate = request.StartDate,
                EndDate = request.EndDate,
                TotalDays = totalDaysInRange,
                TotalPersons = persons.Count
            },
            Metrics = new GroupMetricsDto
            {
                ScheduledDays = totalScheduledDays,
                AttendedDays = totalAttendedDays,
                PersonsWhoAttended = personsWhoAttended,
                AttendanceRate = Math.Round(attendanceRate, 1)
            },
            AttendanceMatrix = attendanceMatrix,
            RawAttendances = rawAttendances
        };
    }
}
