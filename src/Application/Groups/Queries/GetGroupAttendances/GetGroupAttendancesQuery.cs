using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Common.Seguridad;
using CleanArchitecture.Domain.Entities;

namespace CleanArchitecture.Application.Features.Groups.Queries.GetGroupAttendances;

public record GetGroupAttendancesQuery(Guid GroupId) : IRequest<List<GroupAttendanceDto>>;

public class GetGroupAttendancesQueryHandler : IRequestHandler<GetGroupAttendancesQuery, List<GroupAttendanceDto>>
{
    private readonly IApplicationDbContext _context;
    private readonly ITenantContextService _tenantContext;
    private readonly IUser _currentUser;
    private readonly IRolePermissionService _roles;

    public GetGroupAttendancesQueryHandler(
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

    public async Task<List<GroupAttendanceDto>> Handle(GetGroupAttendancesQuery request, CancellationToken cancellationToken)
    {
        // null = SUPER_ADMIN (ve todas); para el resto, su empresa.
        var alcance = await AlcanceDeEmpresa.DeQuienPreguntaAsync(_currentUser, _tenantContext, _roles);

        var groupExists = await _context.Groups
            .AnyAsync(g => g.GroupId == request.GroupId
                           && (alcance == null || g.TenantId == alcance), cancellationToken);

        if (!groupExists)
        {
            throw new NotFoundException(nameof(Group), request.GroupId.ToString());
        }

        var attendances = await _context.Attendances
            .Where(a => a.GroupId == request.GroupId
                        && (alcance == null || a.TenantId == alcance))
            .OrderByDescending(a => a.Timestamp)
            .Take(10)
            .ToListAsync(cancellationToken);

        var personIds = attendances.Select(a => a.PersonaId).Distinct().ToList();
        var persons = new Dictionary<Guid, Persona>();

        if (personIds.Count > 0)
        {
            persons = await _context.Personas
                .Where(p => personIds.Contains(p.PersonaId))
                .ToDictionaryAsync(p => p.PersonaId, cancellationToken);
        }

        var attendanceDtos = attendances.Select(a => new GroupAttendanceDto
        {
            AttendanceId = a.AttendanceId,
            PersonId = a.PersonaId,
            PersonFullName = persons.ContainsKey(a.PersonaId)
                ? $"{persons[a.PersonaId].FirstName} {persons[a.PersonaId].LastName}".Trim()
                : "Desconocido",
            Timestamp = a.Timestamp,
            AttendanceType = a.AttendanceType.ToString(),
            AuthenticationMethod = a.AuthenticationMethod.ToString(),
            PhysicalDeviceId = a.PhysicalDeviceId,  // 🔄 CAMBIO
            Status = a.Status.ToString(),
            BiometricPassed = a.BiometricPassed,
            IsGeoValid = a.IsGeoValid,
            CreatedAt = a.Created.DateTime
        }).ToList();

        return attendanceDtos;
    }
}
