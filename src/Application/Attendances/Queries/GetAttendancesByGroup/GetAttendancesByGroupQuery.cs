using CleanArchitecture.Application.Common.Exceptions;
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Common.Mappings;
using CleanArchitecture.Application.Common.Models;
using CleanArchitecture.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using ValidationException = FluentValidation.ValidationException;

namespace CleanArchitecture.Application.Features.Attendances.Queries.GetAttendancesByGroup;

public record GetAttendancesByGroupQuery : IRequest<PaginatedList<AttendanceHistoryDto>>
{
    public Guid GroupId { get; init; }
    public Guid? PersonId { get; init; }
    public int PageNumber { get; init; } = 1;
    public int PageSize { get; init; } = 50;
    public DateTime? FromDate { get; init; }
    public DateTime? ToDate { get; init; }
    public AttendanceType? AttendanceType { get; init; }
    public AttendanceStatus? Status { get; init; }
    public string? SearchTerm { get; init; }
    public string? SortBy { get; init; } = "Timestamp";
    public string? SortDirection { get; init; } = "DESC";
}

public class GetAttendancesByGroupQueryHandler : IRequestHandler<GetAttendancesByGroupQuery, PaginatedList<AttendanceHistoryDto>>
{
    private readonly IApplicationDbContext _context;
    private readonly IRolePermissionService _permissionService;
    private readonly IUser _currentUserService;

    public GetAttendancesByGroupQueryHandler(
        IApplicationDbContext context,
        IRolePermissionService permissionService,
        IUser currentUserService)
    {
        _context = context;
        _permissionService = permissionService;
        _currentUserService = currentUserService;
    }

    public async Task<PaginatedList<AttendanceHistoryDto>> Handle(GetAttendancesByGroupQuery request, CancellationToken cancellationToken)
    {
        var securityContext = await ValidateAndGetSecurityContextAsync();
        await ValidateGroupAccessAsync(securityContext, request.GroupId, cancellationToken);
        var dateRange = ValidateDateRangeConstraints(request);
        var query = BuildSecureQuery(securityContext, request);
        query = ApplyFilters(query, request, dateRange);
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
            CanViewOwnAttendances = userRoles.Contains("WORKER"),
            IsGlobalUser = currentUser.TenantId == null
        };
    }

    private async Task ValidateGroupAccessAsync(AttendanceSecurityContext context, Guid groupId, CancellationToken cancellationToken)
    {
        if (context.IsGlobalUser && context.PersonaRoles.Contains("SUPER_ADMIN")) return;

        var requestedGroup = await _context.Groups
            .FirstOrDefaultAsync(g => g.GroupId == groupId && g.IsActive, cancellationToken);

        if (requestedGroup == null)
            throw new Exception("Grupo no encontrado o inactivo");

        if (context.CanViewAllTenantAttendances && context.TenantId.HasValue)
        {
            if (requestedGroup.TenantId != context.TenantId.Value)
                throw new ForbiddenAccessException();
            return;
        }

        if (context.CanViewGroupAttendances)
        {
            if (requestedGroup.LeaderPersonaId != context.PersonaId)
                throw new ForbiddenAccessException();

            if (context.TenantId.HasValue && requestedGroup.TenantId != context.TenantId.Value)
                throw new ForbiddenAccessException();
            return;
        }

        if (context.CanViewOwnAttendances)
            throw new ForbiddenAccessException();

        throw new ForbiddenAccessException();
    }

    private static DateRangeConstraints ValidateDateRangeConstraints(GetAttendancesByGroupQuery request)
    {
        DateTime fromDate = request.FromDate ?? DateTime.Today;
        DateTime toDate = request.ToDate ?? DateTime.Today.AddDays(1).AddTicks(-1);

        if (!request.FromDate.HasValue && !request.ToDate.HasValue)
        {
            fromDate = DateTime.Today.AddDays(-30);
            toDate = DateTime.Today.AddDays(1).AddTicks(-1);
        }

        var daysDifference = (toDate.Date - fromDate.Date).Days;
        const int maxAllowedDays = 90;

        if (daysDifference > maxAllowedDays)
        {
            throw new ValidationException(
                $"El rango de fechas no puede exceder {maxAllowedDays} días para consultas por grupo. " +
                $"Rango solicitado: {daysDifference} días.");
        }

        return new DateRangeConstraints { FromDate = fromDate, ToDate = toDate };
    }

    private IQueryable<Attendance> BuildSecureQuery(AttendanceSecurityContext context, GetAttendancesByGroupQuery request)
    {
        var query = _context.Attendances
            .Include(a => a.Persona)
            .Include(a => a.Group)
            .Where(a => a.GroupId == request.GroupId);

        if (!(context.IsGlobalUser && context.PersonaRoles.Contains("SUPER_ADMIN")))
        {
            if (context.CanViewAllTenantAttendances && context.TenantId.HasValue)
                query = query.Where(a => a.TenantId == context.TenantId.Value);
            else if (context.CanViewGroupAttendances)
            {
                var leaderGroups = _context.Groups
                    .Where(g => g.LeaderPersonaId == context.PersonaId && g.IsActive)
                    .Select(g => g.GroupId);
                query = query.Where(a => leaderGroups.Contains(a.GroupId));
            }
        }

        return query;
    }

    private static IQueryable<Attendance> ApplyFilters(IQueryable<Attendance> query, GetAttendancesByGroupQuery request, DateRangeConstraints dateRange)
    {
        query = query.Where(a => a.Timestamp >= dateRange.FromDate && a.Timestamp <= dateRange.ToDate);

        if (request.PersonId.HasValue)
            query = query.Where(a => a.PersonaId == request.PersonId.Value);

        if (request.AttendanceType.HasValue)
            query = query.Where(a => a.AttendanceType == request.AttendanceType.Value);

        if (request.Status.HasValue)
            query = query.Where(a => a.Status == request.Status.Value);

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

    private static IQueryable<Attendance> ApplySorting(IQueryable<Attendance> query, GetAttendancesByGroupQuery request)
    {
        var isDescending = request.SortDirection?.ToUpper() == "DESC";

        return request.SortBy?.ToLower() switch
        {
            "person" => isDescending ? query.OrderByDescending(a => a.Persona.LastName) : query.OrderBy(a => a.Persona.LastName),
            "type" => isDescending ? query.OrderByDescending(a => a.AttendanceType) : query.OrderBy(a => a.AttendanceType),
            "status" => isDescending ? query.OrderByDescending(a => a.Status) : query.OrderBy(a => a.Status),
            _ => isDescending ? query.OrderByDescending(a => a.Timestamp) : query.OrderBy(a => a.Timestamp)
        };
    }
}

// EXCEPCIONES Y CLASES HELPER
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
