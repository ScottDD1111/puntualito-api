using CleanArchitecture.Application.Common.Exceptions;
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Common.Mappings;
using CleanArchitecture.Application.Common.Models;
using CleanArchitecture.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using ValidationException = FluentValidation.ValidationException;

namespace CleanArchitecture.Application.Features.Attendances.Queries.GetAttendancesByTenantOrPerson;

public record GetAttendancesByTenantOrPersonQuery : IRequest<PaginatedList<AttendanceHistoryDto>>
{
    public Guid? TenantId { get; init; }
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

public class GetAttendancesByTenantOrPersonQueryHandler
    : IRequestHandler<GetAttendancesByTenantOrPersonQuery, PaginatedList<AttendanceHistoryDto>>
{
    private readonly IApplicationDbContext _context;
    private readonly IRolePermissionService _permissionService;
    private readonly IUser _currentUserService;

    public GetAttendancesByTenantOrPersonQueryHandler(
        IApplicationDbContext context,
        IRolePermissionService permissionService,
        IUser currentUserService)
    {
        _context = context;
        _permissionService = permissionService;
        _currentUserService = currentUserService;
    }

    public async Task<PaginatedList<AttendanceHistoryDto>> Handle(GetAttendancesByTenantOrPersonQuery request, CancellationToken cancellationToken)
    {
        var securityContext = await ValidateAndGetSecurityContextAsync();
        await ValidateRequestAccessAsync(securityContext, request, cancellationToken);
        var dateRange = ValidateDateRangeConstraints(request);
        
        var query = _context.Attendances
            .Include(a => a.Persona)
            .Include(a => a.Group)
            .ThenInclude(g => g.Tenant)
            .AsQueryable();

        query = ApplySecurityFilters(query, securityContext, request);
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

    private static DateRangeConstraints ValidateDateRangeConstraints(GetAttendancesByTenantOrPersonQuery request)
    {
        DateTime fromDate = request.FromDate ?? DateTime.Today;
        DateTime toDate = request.ToDate ?? DateTime.Today.AddDays(1).AddTicks(-1);

        if (!request.FromDate.HasValue && !request.ToDate.HasValue)
        {
            fromDate = DateTime.Today;
            toDate = DateTime.Today.AddDays(1).AddTicks(-1);
        }

        var daysDifference = (toDate.Date - fromDate.Date).Days;
        int maxAllowedDays;

        if (request.PersonId.HasValue)
        {
            maxAllowedDays = 90;
        }
        else if (request.TenantId.HasValue)
        {
            maxAllowedDays = 30;
        }
        else
        {
            maxAllowedDays = 7;
        }

        if (daysDifference > maxAllowedDays)
        {
            throw new ValidationException(
                $"El rango de fechas no puede exceder {maxAllowedDays} días. " +
                $"Rango solicitado: {daysDifference} días.");
        }

        return new DateRangeConstraints { FromDate = fromDate, ToDate = toDate };
    }

    private async Task ValidateRequestAccessAsync(AttendanceSecurityContext context, GetAttendancesByTenantOrPersonQuery request, CancellationToken cancellationToken)
    {
        if (context.IsGlobalUser && context.PersonaRoles.Contains("SUPER_ADMIN")) return;

        if (request.TenantId.HasValue)
            await ValidateTenantAccessAsync(context, request.TenantId.Value, cancellationToken);

        if (request.PersonId.HasValue)
            await ValidatePersonAccessAsync(context, request.PersonId.Value, cancellationToken);

        if (!request.TenantId.HasValue && !request.PersonId.HasValue)
            ValidateGeneralAccess(context);
    }

    private async Task ValidateTenantAccessAsync(AttendanceSecurityContext context, Guid requestedTenantId, CancellationToken cancellationToken)
    {
        var tenantExists = await _context.Tenants.AnyAsync(t => t.TenantId == requestedTenantId && t.IsActive, cancellationToken);
        if (!tenantExists)
            throw new Exception("Tenant no encontrado o inactivo");

        if (context.CanViewAllTenantAttendances)
        {
            if (!context.TenantId.HasValue || context.TenantId.Value != requestedTenantId)
                throw new ForbiddenAccessException();
            return;
        }

        throw new ForbiddenAccessException();
    }

    private async Task ValidatePersonAccessAsync(AttendanceSecurityContext context, Guid personId, CancellationToken cancellationToken)
    {
        var requestedPerson = await _context.Personas.FirstOrDefaultAsync(p => p.PersonaId == personId && p.IsActive, cancellationToken);
        if (requestedPerson == null)
            throw new Exception("Persona no encontrada o inactiva");

        if (context.CanViewAllTenantAttendances && context.TenantId.HasValue)
        {
            if (requestedPerson.TenantId != context.TenantId.Value)
                throw new ForbiddenAccessException();
            return;
        }

        if (context.CanViewGroupAttendances)
        {
            var isLeaderOfPersonGroup = await _context.Groups
                .AnyAsync(g => g.GroupId == requestedPerson.GroupId && g.LeaderPersonaId == context.PersonaId && g.IsActive, cancellationToken);

            if (!isLeaderOfPersonGroup)
                throw new ForbiddenAccessException();

            if (context.TenantId.HasValue && requestedPerson.TenantId != context.TenantId.Value)
                throw new ForbiddenAccessException();
            return;
        }

        if (context.CanViewOwnAttendances)
        {
            var userPerson = await _context.Personas.FirstOrDefaultAsync(p => p.PersonaId == context.PersonaId, cancellationToken);
            if (userPerson == null || userPerson.PersonaId != personId)
                throw new ForbiddenAccessException();
            return;
        }

        throw new ForbiddenAccessException();
    }

    private static void ValidateGeneralAccess(AttendanceSecurityContext context)
    {
        if (!context.CanViewAllTenantAttendances)
            throw new ForbiddenAccessException();
    }

    private IQueryable<Attendance> ApplySecurityFilters(IQueryable<Attendance> query, AttendanceSecurityContext context, GetAttendancesByTenantOrPersonQuery request)
    {
        if (context.IsGlobalUser && context.PersonaRoles.Contains("SUPER_ADMIN"))
        {
            if (request.TenantId.HasValue)
                query = query.Where(a => a.TenantId == request.TenantId.Value);
            if (request.PersonId.HasValue)
                query = query.Where(a => a.PersonaId == request.PersonId.Value);
            return query;
        }

        if (context.CanViewAllTenantAttendances && context.TenantId.HasValue)
        {
            query = query.Where(a => a.TenantId == context.TenantId.Value);
            if (request.PersonId.HasValue)
                query = query.Where(a => a.PersonaId == request.PersonId.Value);
            return query;
        }

        if (context.CanViewGroupAttendances)
        {
            var leaderGroups = _context.Groups
                .Where(g => g.LeaderPersonaId == context.PersonaId && g.IsActive)
                .Select(g => g.GroupId);
            query = query.Where(a => leaderGroups.Contains(a.GroupId));
            if (request.PersonId.HasValue)
                query = query.Where(a => a.PersonaId == request.PersonId.Value);
            return query;
        }

        if (context.CanViewOwnAttendances)
        {
            var userPersonId = _context.Personas.Where(p => p.PersonaId == context.PersonaId).Select(p => p.PersonaId).FirstOrDefault();
            if (userPersonId != Guid.Empty)
                query = query.Where(a => a.PersonaId == userPersonId);
            else
                query = query.Where(a => false);
            return query;
        }

        return query.Where(a => false);
    }

    private static IQueryable<Attendance> ApplyFilters(IQueryable<Attendance> query, GetAttendancesByTenantOrPersonQuery request, DateRangeConstraints dateRange)
    {
        query = query.Where(a => a.Timestamp >= dateRange.FromDate && a.Timestamp <= dateRange.ToDate);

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

    private static IQueryable<Attendance> ApplySorting(IQueryable<Attendance> query, GetAttendancesByTenantOrPersonQuery request)
    {
        var isDescending = request.SortDirection?.ToUpper() == "DESC";

        return request.SortBy?.ToLower() switch
        {
            "person" => isDescending ? query.OrderByDescending(a => a.Persona.LastName) : query.OrderBy(a => a.Persona.LastName),
            "group" => isDescending ? query.OrderByDescending(a => a.Group.Name) : query.OrderBy(a => a.Group.Name),
            "type" => isDescending ? query.OrderByDescending(a => a.AttendanceType) : query.OrderBy(a => a.AttendanceType),
            "status" => isDescending ? query.OrderByDescending(a => a.Status) : query.OrderBy(a => a.Status),
            _ => isDescending ? query.OrderByDescending(a => a.Timestamp) : query.OrderBy(a => a.Timestamp)
        };
    }
}

// CLASES HELPER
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

