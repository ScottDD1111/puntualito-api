using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Common.Seguridad;
using CleanArchitecture.Application.Reports.Dtos;
using CleanArchitecture.Domain.Enums;
using CleanArchitecture.Application.Common.Security;

namespace CleanArchitecture.Application.Features.Reports.Queries.GetPersonAttendanceDetail;

// DIRECTOR tambien, porque /director/reportes y /director/personas existen en el router.
// NO lleva DIRECTOR a proposito. Se verifico que ninguna pantalla viva de director llama a
// /reports/*: DirectorReportsPage monta TodaySummaryContent y GroupMetricsContent, que usan
// useAttendanceSummaries. El unico componente que si los usa —DirectorGroupReportContent— no
// esta montado en ninguna ruta.
//
// Y si se revive, el rol DIRECTOR a secas NO alcanza: habria que acotar al grupo que ese
// director tiene asignado, porque si no un director lee el grupo de otro. Eso es logica de
// handler, no un atributo, asi que se decide cuando la pantalla exista de verdad.
[Authorize(Roles = "ADMIN,SUPER_ADMIN")]
public record GetPersonAttendanceDetailQuery(
    Guid PersonId,
    DateTime StartDate,
    DateTime EndDate
) : IRequest<PersonAttendanceDetailDto>;

public class GetPersonAttendanceDetailQueryHandler
    : IRequestHandler<GetPersonAttendanceDetailQuery, PersonAttendanceDetailDto>
{
    private readonly IApplicationDbContext _context;
    private readonly ITenantContextService _tenantContext;
    private readonly IUser _currentUser;
    private readonly IRolePermissionService _roles;

    public GetPersonAttendanceDetailQueryHandler(
        IApplicationDbContext context,
        ITenantContextService tenantContext,
        IUser currentUser,
        IRolePermissionService roles)
    {
        _context = context;
        _tenantContext = tenantContext;
        _currentUser = currentUser;
        _roles = roles;
    }

    public async Task<PersonAttendanceDetailDto> Handle(
        GetPersonAttendanceDetailQuery request,
        CancellationToken cancellationToken)
    {
        // null = SUPER_ADMIN; para el resto, su empresa. Ver AlcanceDeEmpresa.cs.
        var alcance = await AlcanceDeEmpresa.DeQuienPreguntaAsync(_currentUser, _tenantContext, _roles);

        // 1. Validar que la persona existe EN SU EMPRESA y obtener su grupo
        var person = await _context.Personas
            .Include(p => p.Group)
            .FirstOrDefaultAsync(
                p => p.PersonaId == request.PersonId
                     && (alcance == null || p.TenantId == alcance),
                cancellationToken);

        if (person == null)
        {
            throw new NotFoundException("Persona", request.PersonId.ToString());
        }

        // 2. Obtener todas las asistencias en el rango de fechas
        // Solo incluir asistencias válidas (Synced o Approved), excluir PendingApproval, Rejected, Cancelled
        var validStatuses = new[] { AttendanceStatus.Synced, AttendanceStatus.Approved };
        var attendances = await _context.Attendances
            .Where(a => a.PersonaId == request.PersonId
                     && a.Timestamp.Date >= request.StartDate.Date
                     && a.Timestamp.Date <= request.EndDate.Date
                     && validStatuses.Contains(a.Status))
            .OrderBy(a => a.Timestamp)
            .ToListAsync(cancellationToken);

        // 3. Obtener información de supervisores (si existe)
        var supervisorIds = attendances
            .Where(a => a.MarkedByPersonaId.HasValue)
            .Select(a => a.MarkedByPersonaId!.Value)
            .Distinct()
            .ToList();

        var supervisors = new Dictionary<Guid, string>();
        if (supervisorIds.Any())
        {
            supervisors = await _context.Personas
                .Where(u => supervisorIds.Contains(u.PersonaId))
                .ToDictionaryAsync(
                    u => u.PersonaId,
                    u => $"{u.FirstName} {u.LastName}".Trim(),
                    cancellationToken
                );
        }

        // 4. Calcular métricas del período
        var totalDays = (request.EndDate.Date - request.StartDate.Date).Days + 1;
        var daysWithRegister = attendances.Select(a => a.Timestamp.Date).Distinct().Count();
        var daysWithoutRegister = totalDays - daysWithRegister;
        var attendanceRate = totalDays > 0 ? (daysWithRegister * 100.0 / totalDays) : 0;

        // 5. Crear detalle día por día
        var dailyDetailList = new List<DailyAttendanceDetailDto>();
        var currentDate = request.StartDate.Date;

        while (currentDate <= request.EndDate.Date)
        {
            var dayAttendances = attendances
                .Where(a => a.Timestamp.Date == currentDate)
                .ToList();

            if (dayAttendances.Any())
            {
                // Si hay múltiples registros el mismo día, tomar el primero
                var attendance = dayAttendances.First();

                dailyDetailList.Add(new DailyAttendanceDetailDto
                {
                    Date = currentDate,
                    HasRegister = true,
                    RegisterTime = attendance.Timestamp.ToString("HH:mm:ss"),
                    Method = attendance.AuthenticationMethod.ToString(),
                    SupervisorName = attendance.MarkedByPersonaId.HasValue && supervisors.ContainsKey(attendance.MarkedByPersonaId.Value)
                        ? supervisors[attendance.MarkedByPersonaId.Value]
                        : null,
                    EvidenceFileId = attendance.EvidenceFileId,
                    Location = attendance.GeoLat != 0 && attendance.GeoLng != 0
                        ? new LocationDto
                        {
                            Lat = (double)attendance.GeoLat,
                            Lng = (double)attendance.GeoLng
                        }
                        : null
                });
            }
            else
            {
                // Día sin registro
                dailyDetailList.Add(new DailyAttendanceDetailDto
                {
                    Date = currentDate,
                    HasRegister = false
                });
            }

            currentDate = currentDate.AddDays(1);
        }

        // 6. Construir DTO de respuesta
        return new PersonAttendanceDetailDto
        {
            Person = new PersonInfoDto
            {
                Id = person.PersonaId,
                FullName = $"{person.FirstName} {person.LastName}".Trim(),
                DocumentNumber = person.DocumentNumber ?? string.Empty,
                Groups = person.Group != null
                    ? new List<GroupInfoDto>
                    {
                        new GroupInfoDto
                        {
                            Id = person.Group.GroupId,
                            Name = person.Group.Name
                        }
                    }
                    : new List<GroupInfoDto>()
            },
            Summary = new AttendanceSummaryDto
            {
                TotalDays = totalDays,
                DaysWithRegister = daysWithRegister,
                DaysWithoutRegister = daysWithoutRegister,
                AttendanceRate = Math.Round(attendanceRate, 2)
            },
            DailyDetail = dailyDetailList
        };
    }
}
