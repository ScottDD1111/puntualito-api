using CleanArchitecture.Application.Common.Exceptions;
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Features.Dashboard.Dtos;
using CleanArchitecture.Domain.Entities;

namespace CleanArchitecture.Application.Features.Dashboard.Queries.GetDirectorDashboard;

public record GetDirectorDashboardQuery : IRequest<DirectorDashboardDto>
{
    /// <summary>
    /// GroupId opcional. Si no se proporciona, usa el primer grupo asignado al director.
    /// </summary>
    public Guid? GroupId { get; init; }
}

public class GetDirectorDashboardQueryHandler
    : IRequestHandler<GetDirectorDashboardQuery, DirectorDashboardDto>
{
    private readonly IApplicationDbContext _context;
    private readonly IUser _currentUser;
    private readonly ITenantContextService _tenantContext;

    public GetDirectorDashboardQueryHandler(
        IApplicationDbContext context,
        IUser currentUser,
        ITenantContextService tenantContext)
    {
        _context = context;
        _currentUser = currentUser;
        _tenantContext = tenantContext;
    }

    public async Task<DirectorDashboardDto> Handle(
        GetDirectorDashboardQuery request,
        CancellationToken cancellationToken)
    {
        // Validar permisos y obtener groupId del director
        var (tenantId, groupId) = await ValidateAndGetGroupIdAsync(request.GroupId, cancellationToken);

        var now = DateTime.UtcNow;
        var today = DateOnly.FromDateTime(now);
        var last7Days = today.AddDays(-6);  // 6 días atrás + hoy = 7 días

        // Ejecutar queries limitadas a SU grupo
        var metrics = await GetDirectorMetricsAsync(groupId, today, cancellationToken);
        var recentAttendances = await GetRecentAttendancesAsync(groupId, cancellationToken);
        var groupInfo = await GetGroupInfoAsync(groupId, cancellationToken);

        return new DirectorDashboardDto
        {
            Metrics = metrics,
            RecentAttendances = recentAttendances,
            GroupInfo = groupInfo
        };
    }

    private async Task<(Guid tenantId, Guid groupId)> ValidateAndGetGroupIdAsync(Guid? requestedGroupId, CancellationToken cancellationToken)
    {
        // Obtener TenantId del contexto
        var tenantId = _tenantContext.GetTenantId();
        if (!tenantId.HasValue)
        {
            throw new UnauthorizedAccessException("No se pudo determinar el tenant del usuario");
        }

        // Validar usuario y obtener su groupId
        var currentUserId = _currentUser.PersonaId;
        if (string.IsNullOrEmpty(currentUserId) || !Guid.TryParse(currentUserId, out var userGuid))
        {
            throw new UnauthorizedAccessException("Usuario no autenticado");
        }

        // Verificar que tiene rol DIRECTOR o superior (ADMIN tiene nivel 2, DIRECTOR nivel 3)
        // ADMIN puede acceder a todo lo que DIRECTOR puede ver
        var allowedRoles = new[] { "DIRECTOR", "ADMIN" };
        var hasRequiredRole = await _context.PersonaRoles
            .Include(ur => ur.Role)
            .Where(ur => ur.PersonaId == userGuid
                && ur.IsActive
                && (ur.ExpiresAt == null || ur.ExpiresAt > DateTimeOffset.UtcNow)
                && allowedRoles.Contains(ur.Role!.RoleKey))
            .AnyAsync(cancellationToken);

        if (!hasRequiredRole)
        {
            throw new ForbiddenAccessException();
        }

        // Verificar si es ADMIN (tiene acceso a todos los grupos del tenant)
        var isAdmin = await _context.PersonaRoles
            .Include(ur => ur.Role)
            .Where(ur => ur.PersonaId == userGuid
                && ur.IsActive
                && (ur.ExpiresAt == null || ur.ExpiresAt > DateTimeOffset.UtcNow)
                && ur.Role!.RoleKey == "ADMIN")
            .AnyAsync(cancellationToken);

        // Si se proporciona un groupId específico, validar que el usuario tiene acceso
        if (requestedGroupId.HasValue)
        {
            var hasAccessToGroup = await _context.Groups
                .Where(g => g.GroupId == requestedGroupId.Value
                    && g.TenantId == tenantId.Value
                    && g.IsActive
                    && (isAdmin || g.DirectorPersonaId == userGuid)) // ADMIN tiene acceso a todos
                .AnyAsync(cancellationToken);

            if (!hasAccessToGroup)
            {
                throw new ForbiddenAccessException();
            }

            return (tenantId.Value, requestedGroupId.Value);
        }

        // Si no se proporciona groupId, buscar el primer grupo
        // Para ADMIN: cualquier grupo del tenant
        // Para DIRECTOR: solo grupos donde es Director
        var groupQuery = _context.Groups
            .Where(g => g.TenantId == tenantId.Value && g.IsActive);

        if (!isAdmin)
        {
            groupQuery = groupQuery.Where(g => g.DirectorPersonaId == userGuid);
        }

        var targetGroup = await groupQuery.FirstOrDefaultAsync(cancellationToken);

        if (targetGroup == null)
        {
            throw new ForbiddenAccessException();
        }

        return (tenantId.Value, targetGroup.GroupId);
    }
    private async Task<DirectorMetricsDto> GetDirectorMetricsAsync(
        Guid groupId,
        DateOnly today,
        CancellationToken cancellationToken)
    {
        var todayStart = today.ToDateTime(TimeOnly.MinValue);
        var todayEnd = today.ToDateTime(TimeOnly.MaxValue);

        var thisMonthStart = new DateOnly(today.Year, today.Month, 1).ToDateTime(TimeOnly.MinValue);
        var thisMonthEnd = today.ToDateTime(TimeOnly.MaxValue);

        // Total de personas en MI grupo (activas)
        var totalPersonsInGroup = await _context.Personas
            .Where(p => p.GroupId == groupId && p.IsActive)
            .CountAsync(cancellationToken);

        // Asistencias HOY en MI grupo
        var attendancesToday = await _context.Attendances
            .Where(a => a.GroupId == groupId
                && a.Timestamp >= todayStart
                && a.Timestamp <= todayEnd)
            .CountAsync(cancellationToken);

        // Asistencias ESTE MES en MI grupo
        var attendancesThisMonth = await _context.Attendances
            .Where(a => a.GroupId == groupId
                && a.Timestamp >= thisMonthStart
                && a.Timestamp <= thisMonthEnd)
            .CountAsync(cancellationToken);

        return new DirectorMetricsDto
        {
            TotalPersonsInGroup = totalPersonsInGroup,
            AttendancesToday = attendancesToday,
            AttendancesThisMonth = attendancesThisMonth
        };
    }

    private async Task<List<RecentAttendanceDto>> GetRecentAttendancesAsync(
        Guid groupId,
        CancellationToken cancellationToken)
    {
        var recentAttendances = await _context.Attendances
            .Include(a => a.Persona)
            .Where(a => a.GroupId == groupId)
            .OrderByDescending(a => a.Timestamp)
            .Take(10)
            .Select(a => new RecentAttendanceDto
            {
                AttendanceId = a.AttendanceId,
                PersonName = $"{a.Persona.FirstName} {a.Persona.LastName}",
                Timestamp = a.Timestamp,
                Type = a.AttendanceType.ToString(),
                Method = a.AuthenticationMethod.ToString()
            })
            .ToListAsync(cancellationToken);

        return recentAttendances ?? new List<RecentAttendanceDto>();
    }

    private async Task<DirectorGroupInfoDto> GetGroupInfoAsync(
        Guid groupId,
        CancellationToken cancellationToken)
    {
        var group = await _context.Groups
            .Include(g => g.GroupTypeDefinition)
            .Include(g => g.Leader)
            .Where(g => g.GroupId == groupId)
            .Select(g => new DirectorGroupInfoDto
            {
                GroupId = g.GroupId,
                GroupName = g.Name,
                GroupType = g.GroupTypeDefinition!.DisplayName,
                LeaderName = g.Leader != null ? $"{g.Leader.FirstName} {g.Leader.LastName}" : null,
                IsActive = g.IsActive
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (group == null)
        {
            throw new NotFoundException(nameof(Group), groupId.ToString());
        }

        return group;
    }
}

