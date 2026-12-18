using CleanArchitecture.Application.Common.Exceptions;
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Common.Mappings;
using CleanArchitecture.Application.Common.Models;
using CleanArchitecture.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using ValidationException = FluentValidation.ValidationException;

namespace CleanArchitecture.Application.Features.Attendances.Queries.GetAttendanceHistoryByPersonId;

public record GetAttendanceHistoryByPersonIdQuery : IRequest<PaginatedList<AttendanceHistoryDto>>
{
    public Guid PersonId { get; init; }
    public int PageNumber { get; init; } = 1;
    public int PageSize { get; init; } = 20;
    public DateTime? FromDate { get; init; }
    public DateTime? ToDate { get; init; }
    public AttendanceType? AttendanceType { get; init; }
    public string? SortBy { get; init; } = "Timestamp";
    public string? SortDirection { get; init; } = "DESC";
}

public class GetAttendanceHistoryByPersonIdQueryHandler : IRequestHandler<GetAttendanceHistoryByPersonIdQuery, PaginatedList<AttendanceHistoryDto>>
{
    private readonly IApplicationDbContext _context;
    private readonly IRolePermissionService _permissionService;
    private readonly IUser _currentUserService;

    public GetAttendanceHistoryByPersonIdQueryHandler(
        IApplicationDbContext context,
        IRolePermissionService permissionService,
        IUser currentUserService)
    {
        _context = context;
        _permissionService = permissionService;
        _currentUserService = currentUserService;
    }

    public async Task<PaginatedList<AttendanceHistoryDto>> Handle(GetAttendanceHistoryByPersonIdQuery request, CancellationToken cancellationToken)
    {
        // Validar permisos y obtener contexto de seguridad
        var securityContext = await ValidateAndGetSecurityContextAsync();

        // Verificar si el usuario puede acceder a los datos de esta persona específica
        await ValidatePersonAccessAsync(securityContext, request.PersonId, cancellationToken);

        var dateRange = ValidateDateRangeConstraints(request);

        // Construir query con filtros de seguridad
        var query = BuildSecureQuery(securityContext, request);

        // Aplicar filtros adicionales usando las fechas validadas
        query = ApplyFilters(query, request, dateRange);

        // Aplicar ordenamiento
        query = ApplySorting(query, request);

        // Proyectar a DTO y paginar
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
                PhysicalDeviceId = a.PhysicalDeviceId,
                SyncedAt = a.SyncedAt,
                CreatedAt = a.Created,
                AuthenticationMethod = a.AuthenticationMethod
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

    private async Task ValidatePersonAccessAsync(AttendanceSecurityContext context, Guid personId, CancellationToken cancellationToken)
    {
        // SUPER_ADMIN global puede ver cualquier persona
        if (context.IsGlobalUser && context.PersonaRoles.Contains("SUPER_ADMIN"))
        {
            return;
        }

        // Obtener información de la persona solicitada
        var requestedPerson = await _context.Personas
            .FirstOrDefaultAsync(p => p.PersonaId == personId, cancellationToken);

        if (requestedPerson == null)
        {
            throw new Exception("Persona no encontrada");
        }

        // ADMIN/DIRECTOR: Solo personas de su mismo tenant
        if (context.CanViewAllTenantAttendances && context.TenantId.HasValue)
        {
            if (requestedPerson.TenantId != context.TenantId.Value)
            {
                throw new ForbiddenAccessException();
            }
            return;
        }

        // LEADER: Solo personas de grupos que lidera
        if (context.CanViewGroupAttendances)
        {
            var leaderGroups = await _context.Groups
                .Where(g => g.LeaderPersonaId == context.PersonaId && g.IsActive)
                .Select(g => g.GroupId)
                .ToListAsync(cancellationToken);

            if (!requestedPerson.GroupId.HasValue || !leaderGroups.Contains(requestedPerson.GroupId.Value))
            {
                throw new ForbiddenAccessException();
            }
            return;
        }

        // WORKER: Solo puede ver su propia información
        if (context.CanViewOwnAttendances)
        {
            var userPersonIds = await _context.Personas
                .Where(p => p.PersonaId == context.PersonaId && p.IsActive)
                .Select(p => p.PersonaId)
                .ToListAsync(cancellationToken);

            if (!userPersonIds.Contains(personId))
            {
                throw new ForbiddenAccessException();
            }
            return;
        }

        // Si llegamos aquí, el usuario no tiene ningún permiso válido
        throw new ForbiddenAccessException();
    }

    private static DateRangeConstraints ValidateDateRangeConstraints(GetAttendanceHistoryByPersonIdQuery request)
    {
        DateTime fromDate;
        DateTime toDate;

        // Si no se especificaron fechas, forzar a HOY
        if (!request.FromDate.HasValue && !request.ToDate.HasValue)
        {
            toDate = DateTime.Today.AddDays(1).AddTicks(-1);
            fromDate = DateTime.Today.AddDays(-30); // ← Últimos 30 días
        }
        else
        {
            fromDate = request.FromDate ?? DateTime.Today;
            toDate = request.ToDate ?? DateTime.Today.AddDays(1).AddTicks(-1);
        }

        // Calcular días de diferencia
        var daysDifference = (toDate.Date - fromDate.Date).Days;

        // Como este endpoint SIEMPRE tiene personId, el límite es 90 días
        const int maxAllowedDays = 90;

        if (daysDifference > maxAllowedDays)
        {
            throw new ValidationException(
                $"El rango de fechas no puede exceder {maxAllowedDays} días para consultas por persona. " +
                $"Rango solicitado: {daysDifference} días."
            );
        }

        return new DateRangeConstraints
        {
            FromDate = fromDate,
            ToDate = toDate
        };
    }

    private IQueryable<Attendance> BuildSecureQuery(AttendanceSecurityContext context, GetAttendanceHistoryByPersonIdQuery request)
    {
        var query = _context.Attendances
            .Include(a => a.Persona)
            .Include(a => a.Group)
            .Where(a => a.PersonaId == request.PersonId) // Filtro principal por PersonId
            .AsQueryable();

        // Aplicar filtros de seguridad adicionales según el rol
        if (context.IsGlobalUser && context.PersonaRoles.Contains("SUPER_ADMIN"))
        {
            // SUPER_ADMIN puede ver todo - no aplicar filtros adicionales
            return query;
        }
        else if (context.CanViewAllTenantAttendances && context.TenantId.HasValue)
        {
            // ADMIN/DIRECTOR: Solo asistencias de su tenant (validación adicional)
            query = query.Where(a => a.TenantId == context.TenantId.Value);
        }
        else if (context.CanViewGroupAttendances)
        {
            // LEADER: Solo asistencias de grupos que lidera (validación adicional)
            var leaderGroups = _context.Groups
                .Where(g => g.LeaderPersonaId == context.PersonaId && g.IsActive)
                .Select(g => g.GroupId);

            query = query.Where(a => leaderGroups.Contains(a.GroupId));
        }
        else if (context.CanViewOwnAttendances)
        {
            // WORKER: Solo sus propias asistencias (validación adicional)
            var userPersonIds = _context.Personas
                .Where(p => p.PersonaId == context.PersonaId && p.IsActive)
                .Select(p => p.PersonaId);

            query = query.Where(a => userPersonIds.Contains(a.PersonaId));
        }

        return query;
    }

    // ⭐ MODIFICADO: Ahora recibe DateRangeConstraints
    private static IQueryable<Attendance> ApplyFilters(
        IQueryable<Attendance> query, 
        GetAttendanceHistoryByPersonIdQuery request,
        DateRangeConstraints dateRange)
    {
        // Aplicar rango de fechas validado (siempre se aplica)
        query = query.Where(a => a.Timestamp >= dateRange.FromDate && a.Timestamp <= dateRange.ToDate);

        // Filtro por tipo de asistencia
        if (request.AttendanceType.HasValue)
        {
            query = query.Where(a => a.AttendanceType == request.AttendanceType.Value);
        }

        return query;
    }

    private static IQueryable<Attendance> ApplySorting(IQueryable<Attendance> query, GetAttendanceHistoryByPersonIdQuery request)
    {
        var isDescending = request.SortDirection?.ToUpper() == "DESC";

        return request.SortBy?.ToLower() switch
        {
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
// CLASES HELPER Y EXCEPCIONES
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

