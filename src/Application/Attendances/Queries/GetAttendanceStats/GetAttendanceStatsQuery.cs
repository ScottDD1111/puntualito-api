using CleanArchitecture.Application.Attendances.Dtos.Stats;
using CleanArchitecture.Application.Common.Exceptions;
using CleanArchitecture.Application.Common.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Application.Features.Attendances.Queries.GetAttendanceStats;

public record GetAttendanceStatsQuery : IRequest<AttendanceStatsDto>
{
    public DateTime? Date { get; init; }
    public Guid? GroupId { get; init; }
}

public class GetAttendanceStatsQueryHandler : IRequestHandler<GetAttendanceStatsQuery, AttendanceStatsDto>
{
    private readonly IApplicationDbContext _context;
    private readonly IRolePermissionService _permissionService;
    private readonly IUser _currentUserService;

    public GetAttendanceStatsQueryHandler(
        IApplicationDbContext context,
        IRolePermissionService permissionService,
        IUser currentUserService)
    {
        _context = context;
        _permissionService = permissionService;
        _currentUserService = currentUserService;
    }

    public async Task<AttendanceStatsDto> Handle(GetAttendanceStatsQuery request, CancellationToken cancellationToken)
    {
        var securityContext = await ValidateAndGetSecurityContextAsync();
        var targetDate = request.Date ?? DateTime.Today;

        // Construir query base con filtros de seguridad
        var baseQuery = BuildSecureQuery(securityContext, request.GroupId);

        // Calcular estadísticas del día
        var todayStats = await CalculateDayStatsAsync(baseQuery, targetDate, cancellationToken);

        // Calcular estadísticas del mes
        var monthStats = await CalculateMonthStatsAsync(baseQuery, targetDate, cancellationToken);

        return new AttendanceStatsDto
        {
            Date = targetDate,
            GroupId = request.GroupId,
            Today = todayStats,
            ThisMonth = monthStats
        };
    }

    private async Task<AttendanceSecurityContext> ValidateAndGetSecurityContextAsync()
    {
        var currentUserId = _currentUserService.PersonaId;
        if (string.IsNullOrEmpty(currentUserId) || !Guid.TryParse(currentUserId, out var userGuid))
        {
            throw new UnauthorizedAccessException("Usuario no autenticado");
        }

        var currentUser = await _context.Personas.FirstOrDefaultAsync(u => u.PersonaId == userGuid);
        if (currentUser == null)
        {
            throw new UnauthorizedAccessException("Usuario actual no encontrado");
        }

        var userRoles = await _permissionService.GetUserActiveRolesAsync(userGuid);

        return new AttendanceSecurityContext
        {
            PersonaId = userGuid,
            TenantId = currentUser.TenantId,
            PersonaRoles = userRoles,
            CanViewAllTenantAttendances = userRoles.Any(r => r is "ADMIN" or "DIRECTOR"),
            CanViewGroupAttendances = userRoles.Any(r => r is "LEADER"),
            IsGlobalUser = currentUser.TenantId == null
        };
    }

    private IQueryable<Attendance> BuildSecureQuery(AttendanceSecurityContext context, Guid? groupId)
    {
        var query = _context.Attendances.AsQueryable();

        // Aplicar filtros de seguridad según el rol
        if (context.IsGlobalUser && context.PersonaRoles.Contains("SUPER_ADMIN"))
        {
            // SUPER_ADMIN puede ver todo
        }
        else if (context.CanViewAllTenantAttendances && context.TenantId.HasValue)
        {
            // ADMIN/DIRECTOR: Solo asistencias de su tenant
            query = query.Where(a => a.TenantId == context.TenantId.Value);
        }
        else if (context.CanViewGroupAttendances)
        {
            // LEADER: Solo asistencias de grupos que lidera
            var leaderGroups = _context.Groups
                .Where(g => g.LeaderPersonaId == context.PersonaId && g.IsActive)
                .Select(g => g.GroupId);

            query = query.Where(a => leaderGroups.Contains(a.GroupId));
        }
        else
        {
            throw new ForbiddenAccessException();
        }

        // Filtro adicional por grupo si se especifica
        if (groupId.HasValue)
        {
            query = query.Where(a => a.GroupId == groupId.Value);
        }

        return query;
    }

    private async Task<DayStatsDto> CalculateDayStatsAsync(
        IQueryable<Attendance> baseQuery, 
        DateTime date, 
        CancellationToken cancellationToken)
    {
        var startDate = date.Date;
        var endDate = startDate.AddDays(1);

        var dayQuery = baseQuery.Where(a => a.Timestamp >= startDate && a.Timestamp < endDate);

        var totalRecords = await dayQuery.CountAsync(cancellationToken);
        var totalEntries = await dayQuery.CountAsync(a => a.AttendanceType == Domain.Enums.AttendanceType.CheckIn, cancellationToken);
        var totalExits = await dayQuery.CountAsync(a => a.AttendanceType == Domain.Enums.AttendanceType.CheckOut, cancellationToken);
        var uniquePersons = await dayQuery.Select(a => a.PersonaId).Distinct().CountAsync(cancellationToken);

        return new DayStatsDto
        {
            TotalRecords = totalRecords,
            TotalEntries = totalEntries,
            TotalExits = totalExits,
            UniquePersonsCount = uniquePersons
        };
    }

    private async Task<MonthStatsDto> CalculateMonthStatsAsync(
        IQueryable<Attendance> baseQuery, 
        DateTime date, 
        CancellationToken cancellationToken)
    {
        var startOfMonth = new DateTime(date.Year, date.Month, 1);
        var endOfMonth = startOfMonth.AddMonths(1);

        var monthQuery = baseQuery.Where(a => a.Timestamp >= startOfMonth && a.Timestamp < endOfMonth);

        var totalRecords = await monthQuery.CountAsync(cancellationToken);
        var totalEntries = await monthQuery.CountAsync(a => a.AttendanceType == Domain.Enums.AttendanceType.CheckIn, cancellationToken);
        var totalExits = await monthQuery.CountAsync(a => a.AttendanceType == Domain.Enums.AttendanceType.CheckOut, cancellationToken);
        var uniquePersons = await monthQuery.Select(a => a.PersonaId).Distinct().CountAsync(cancellationToken);

        var daysInMonth = (endOfMonth - startOfMonth).Days;
        var averageRecordsPerDay = daysInMonth > 0 ? (int)Math.Round((double)totalRecords / daysInMonth) : 0;

        return new MonthStatsDto
        {
            TotalRecords = totalRecords,
            TotalEntries = totalEntries,
            TotalExits = totalExits,
            UniquePersonsCount = uniquePersons,
            AverageRecordsPerDay = averageRecordsPerDay
        };
    }
}

