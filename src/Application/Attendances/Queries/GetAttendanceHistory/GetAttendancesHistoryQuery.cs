using CleanArchitecture.Application.Common.Exceptions;
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Common.Models;
using CleanArchitecture.Application.Common.Mappings;
using CleanArchitecture.Domain.Enums;
using CleanArchitecture.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using ValidationException = FluentValidation.ValidationException;
using CleanArchitecture.Domain.Helpers;

namespace CleanArchitecture.Application.Features.Attendances.Queries.GetAttendanceHistory;

public record GetAttendanceHistoryQuery : IRequest<PaginatedList<AttendanceHistoryDto>>
{
    public int PageNumber { get; init; } = 1;
    public int PageSize { get; init; } = 50;
    public Guid? PersonId { get; init; }
    public Guid? GroupId { get; init; }
    public DateTime? FromDate { get; init; }
    public DateTime? ToDate { get; init; }
    public AttendanceType? AttendanceType { get; init; }
    public AttendanceStatus? Status { get; init; }
    public string? SearchTerm { get; init; }
    public string? SortBy { get; init; } = "Timestamp";
    public string? SortDirection { get; init; } = "DESC";
}

public class GetAttendanceHistoryQueryHandler : IRequestHandler<GetAttendanceHistoryQuery, PaginatedList<AttendanceHistoryDto>>
{
    private readonly IApplicationDbContext _context;
    private readonly IRolePermissionService _permissionService;
    private readonly IUser _currentUserService;

    public GetAttendanceHistoryQueryHandler(
        IApplicationDbContext context,
        IRolePermissionService permissionService,
        IUser currentUserService)
    {
        _context = context;
        _permissionService = permissionService;
        _currentUserService = currentUserService;
    }

    public async Task<PaginatedList<AttendanceHistoryDto>> Handle(GetAttendanceHistoryQuery request, CancellationToken cancellationToken)
    {
        // Validar permisos y obtener filtros de seguridad
        var securityContext = await ValidateAndGetSecurityContextAsync();

        // Construir query base con filtros de seguridad
        var query = BuildSecureQuery(securityContext, request);

        // Validar y obtener rango de fechas con defaults aplicados
        var dateRange = ValidateDateRangeConstraints(request);

        // Load tenant timezone for UTC conversion
        var tenantTimezone = "UTC";
        if (securityContext.TenantId.HasValue)
        {
            tenantTimezone = await _context.Tenants
                .Where(t => t.TenantId == securityContext.TenantId.Value)
                .Select(t => t.Timezone)
                .FirstOrDefaultAsync(cancellationToken) ?? "UTC";
        }

        // Aplicar filtros adicionales usando las fechas validadas
        query = ApplyFilters(query, request, dateRange, tenantTimezone);

        // Aplicar ordenamiento
        query = ApplySorting(query, request);

        return await query
    .Select(a => new AttendanceHistoryDto
    {
        AttendanceId = a.AttendanceId,
        PersonId = a.PersonaId,
        PersonName = $"{a.Persona.FirstName} {a.Persona.LastName}",
        PersonDocumentNumber = a.Persona.DocumentNumber ?? string.Empty,
        GroupId = a.GroupId,
        GroupName = a.Group.Name,
        AttendanceType = (int)a.AttendanceType,
        Status = (int)a.Status,
        Timestamp = a.Timestamp,
        GeoLat = a.GeoLat,
        GeoLng = a.GeoLng,
        IsGeoValid = a.IsGeoValid,
        GeoDistanceMeters = a.GeoDistanceMeters,
        BiometricPassed = a.BiometricPassed,
        BiometricConfidence = a.BiometricConfidence,

        // 🆕 AGREGAR ESTE CAMPO:
        AuthenticationMethod = (AuthenticationMethod)a.AuthenticationMethod, // ← Verificar esta línea

        PhysicalDeviceId = a.PhysicalDeviceId,
        SyncedAt = a.SyncedAt,
        CreatedAt = a.Created
    })
    .PaginatedListAsync(request.PageNumber, request.PageSize);
    }

    private async Task<AttendanceSecurityContext> ValidateAndGetSecurityContextAsync()
    {
        var currentUserId = _currentUserService.PersonaId;
        if (string.IsNullOrEmpty(currentUserId) || !Guid.TryParse(currentUserId, out var userGuid))
        {
            throw new UnauthorizedAccessException("Usuario no autenticado");
        }

        var currentUser = await _context.Personas
            .FirstOrDefaultAsync(u => u.PersonaId == userGuid);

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
            CanViewOwnAttendances = userRoles.Contains("WORKER"),
            IsGlobalUser = currentUser.TenantId == null
        };
    }

    private IQueryable<Attendance> BuildSecureQuery(AttendanceSecurityContext context, GetAttendanceHistoryQuery request)
    {
        var query = _context.Attendances
            .Include(a => a.Persona)
            .Include(a => a.Group)
            .AsQueryable();

        // Aplicar filtros de seguridad según el rol
        if (context.IsGlobalUser && context.PersonaRoles.Contains("SUPER_ADMIN"))
        {
            // SUPER_ADMIN puede ver todo - no aplicar filtros
            return query;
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
        else if (context.CanViewOwnAttendances)
        {
            // WORKER: Solo sus propias asistencias
            var userPersonIds = _context.Personas
                .Where(p => p.PersonaId == context.PersonaId && p.IsActive)
                .Select(p => p.PersonaId);

            query = query.Where(a => userPersonIds.Contains(a.PersonaId));
        }
        else
        {
            // Sin permisos - retornar query vacío
            throw new ForbiddenAccessException();
        }

        return query;
    }

    private static DateRangeConstraints ValidateDateRangeConstraints(GetAttendanceHistoryQuery request)
    {
        DateTime fromDate;
        DateTime toDate;

        // Si no se especificaron fechas, default a últimos 30 días
        if (!request.FromDate.HasValue && !request.ToDate.HasValue)
        {
            fromDate = DateTime.Today.AddDays(-30);
            toDate = DateTime.Today.AddDays(1).AddTicks(-1);
        }
        else
        {
            // Si solo viene una fecha, la otra se ajusta
            // ToDate se ajusta al final del día para incluir todo el día
            fromDate = request.FromDate ?? DateTime.Today;
            toDate = request.ToDate.HasValue
                ? request.ToDate.Value.Date.AddDays(1).AddTicks(-1)
                : DateTime.Today.AddDays(1).AddTicks(-1);
        }

        // Calcular días de diferencia
        var daysDifference = (toDate.Date - fromDate.Date).Days;

        // Determinar límite según filtros activos
        int maxAllowedDays;
        string filterContext;

        if (request.PersonId.HasValue)
        {
            maxAllowedDays = 90;
            filterContext = "con filtro de persona";
        }
        else if (request.GroupId.HasValue)
        {
            maxAllowedDays = 90;
            filterContext = "con filtro de grupo";
        }
        else
        {
            maxAllowedDays = 90;
            filterContext = "sin filtros específicos";
        }

        // Validar límite
        if (daysDifference > maxAllowedDays)
        {
            throw new ValidationException(
                $"El rango de fechas no puede exceder {maxAllowedDays} días {filterContext}. " +
                $"Rango solicitado: {daysDifference} días. " +
                $"Por favor, seleccione un grupo o persona específica para consultar rangos mayores."
            );
        }

        return new DateRangeConstraints
        {
            FromDate = fromDate,
            ToDate = toDate
        };
    }

    private static IQueryable<Attendance> ApplyFilters(
        IQueryable<Attendance> query,
        GetAttendanceHistoryQuery request,
        DateRangeConstraints dateRange,
        string tenantTimezone = "UTC")
    {
        if (request.PersonId.HasValue)
        {
            query = query.Where(a => a.PersonaId == request.PersonId);
        }

        if (request.GroupId.HasValue)
        {
            query = query.Where(a => a.GroupId == request.GroupId);
        }

        // Por el helper, no con FindSystemTimeZoneById a pelo: ESA sobrecarga LANZA con una
        // zona que no resuelve, y hasta ahora el validador del Update no la validaba. O sea
        // que alcanzaba con editar la empresa una vez para que el historial entero devolviera
        // 500 hasta que alguien arreglara el campo a mano en la base.
        //
        // Y ConvertTimeToUtc tambien lanza con una hora local que no existe (la que se saltea
        // al adelantar el reloj). Un rango que empiece justo ahi tiraba el listado.
        var utcFrom = HoraLocalDelTenant.AUtc(dateRange.FromDate, tenantTimezone, out _);
        var utcTo = HoraLocalDelTenant.AUtc(dateRange.ToDate, tenantTimezone, out _);

        // Aplicar rango de fechas validado en UTC (siempre se aplica)
        query = query.Where(a => a.Timestamp >= utcFrom && a.Timestamp <= utcTo);

        if (request.AttendanceType.HasValue)
        {
            query = query.Where(a => a.AttendanceType == request.AttendanceType.Value);
        }

        if (request.Status.HasValue)
        {
            query = query.Where(a => a.Status == request.Status.Value);
        }

        if (!string.IsNullOrEmpty(request.SearchTerm))
        {
            var searchTerm = request.SearchTerm.ToLower();
            query = query.Where(a =>
                a.Persona.FirstName.ToLower().Contains(searchTerm) ||
                a.Persona.LastName.ToLower().Contains(searchTerm) ||
                (a.Persona.DocumentNumber != null && a.Persona.DocumentNumber.ToLower().Contains(searchTerm)));
        }

        return query;
    }

    private static IQueryable<Attendance> ApplySorting(IQueryable<Attendance> query, GetAttendanceHistoryQuery request)
    {
        var isDescending = request.SortDirection?.ToUpper() == "DESC";

        return request.SortBy?.ToLower() switch
        {
            "person" => isDescending
                ? query.OrderByDescending(a => a.Persona.LastName)
                : query.OrderBy(a => a.Persona.LastName),
            "group" => isDescending
                ? query.OrderByDescending(a => a.Group.Name)
                : query.OrderBy(a => a.Group.Name),
            "type" => isDescending
                ? query.OrderByDescending(a => a.AttendanceType)
                : query.OrderBy(a => a.AttendanceType),
            "status" => isDescending
                ? query.OrderByDescending(a => a.Status)
                : query.OrderBy(a => a.Status),
            _ => isDescending
                ? query.OrderByDescending(a => a.Timestamp)
                : query.OrderBy(a => a.Timestamp)
        };
    }
}

// ============================================
// CLASES HELPER
// ============================================

public class AttendanceSecurityContext
{
    public Guid PersonaId { get; set; }
    public Guid? TenantId { get; set; }
    public IEnumerable<string> PersonaRoles { get; set; } = [];
    public bool CanViewAllTenantAttendances { get; set; }
    public bool CanViewGroupAttendances { get; set; }
    public bool CanViewOwnAttendances { get; set; }
    public bool IsGlobalUser { get; set; }
}

public class DateRangeConstraints
{
    public DateTime FromDate { get; set; }
    public DateTime ToDate { get; set; }
}

