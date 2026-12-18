using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Common.Mappings;
using CleanArchitecture.Application.Common.Models;
using CleanArchitecture.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Application.Attendances.Queries.GetPendingApprovals;

public record GetPendingApprovalsQuery : IRequest<PaginatedList<PendingApprovalDto>>
{
    public Guid? GroupId { get; init; }
    public int PageNumber { get; init; } = 1;
    public int PageSize { get; init; } = 20;
    public DateTime? FromDate { get; init; }
    public DateTime? ToDate { get; init; }
}

public class PendingApprovalDto
{
    public Guid AttendanceId { get; set; }
    public Guid PersonaId { get; set; }
    public string PersonaName { get; set; } = string.Empty;
    public string PersonaDocumentNumber { get; set; } = string.Empty;
    public Guid GroupId { get; set; }
    public string GroupName { get; set; } = string.Empty;
    public int AttendanceType { get; set; }
    public DateTime Timestamp { get; set; }
    public string? ApprovalReason { get; set; }
    public DateTime CreatedAt { get; set; }

    // Geolocation info
    public decimal GeoLat { get; set; }
    public decimal GeoLng { get; set; }
    public bool IsGeoValid { get; set; }
}

public class GetPendingApprovalsQueryHandler : IRequestHandler<GetPendingApprovalsQuery, PaginatedList<PendingApprovalDto>>
{
    private readonly IApplicationDbContext _context;
    private readonly IRolePermissionService _permissionService;
    private readonly IUser _currentUser;

    public GetPendingApprovalsQueryHandler(
        IApplicationDbContext context,
        IRolePermissionService permissionService,
        IUser currentUser)
    {
        _context = context;
        _permissionService = permissionService;
        _currentUser = currentUser;
    }

    public async Task<PaginatedList<PendingApprovalDto>> Handle(
        GetPendingApprovalsQuery request,
        CancellationToken cancellationToken)
    {
        var currentUserId = _currentUser.PersonaId;
        if (string.IsNullOrEmpty(currentUserId) || !Guid.TryParse(currentUserId, out var userGuid))
        {
            throw new UnauthorizedAccessException("Usuario no autenticado");
        }

        // Get user's tenant and roles
        var currentPersona = await _context.Personas
            .Include(p => p.PersonaRoles)
                .ThenInclude(pr => pr.Role)
            .FirstOrDefaultAsync(p => p.PersonaId == userGuid, cancellationToken);

        if (currentPersona == null)
        {
            throw new UnauthorizedAccessException("Usuario no encontrado");
        }

        var roleKeys = currentPersona.PersonaRoles
            .Where(pr => pr.IsActive)
            .Select(pr => pr.Role?.RoleKey)
            .ToList();

        // Build query based on role
        var query = _context.Attendances
            .Include(a => a.Persona)
            .Include(a => a.Group)
            .Where(a => a.Status == AttendanceStatus.PendingApproval && a.RequiresApproval);

        // Super Admin sees all
        if (roleKeys.Contains("SUPER_ADMIN"))
        {
            // No additional filter
        }
        // Admin sees their tenant
        else if (roleKeys.Contains("ADMIN"))
        {
            if (currentPersona.TenantId.HasValue)
            {
                query = query.Where(a => a.TenantId == currentPersona.TenantId.Value);
            }
        }
        // Director sees their groups
        else if (roleKeys.Contains("DIRECTOR"))
        {
            var directorGroupIds = await _context.Groups
                .Where(g => g.DirectorPersonaId == userGuid && g.IsActive)
                .Select(g => g.GroupId)
                .ToListAsync(cancellationToken);

            query = query.Where(a => directorGroupIds.Contains(a.GroupId));
        }
        else
        {
            // No permission to see pending approvals
            throw new UnauthorizedAccessException("No tienes permiso para ver aprobaciones pendientes");
        }

        // Apply filters
        if (request.GroupId.HasValue)
        {
            query = query.Where(a => a.GroupId == request.GroupId.Value);
        }

        if (request.FromDate.HasValue)
        {
            query = query.Where(a => a.Timestamp >= request.FromDate.Value);
        }

        if (request.ToDate.HasValue)
        {
            query = query.Where(a => a.Timestamp <= request.ToDate.Value);
        }

        // Order by timestamp descending (most recent first)
        query = query.OrderByDescending(a => a.Timestamp);

        return await query
            .Select(a => new PendingApprovalDto
            {
                AttendanceId = a.AttendanceId,
                PersonaId = a.PersonaId,
                PersonaName = $"{a.Persona.FirstName} {a.Persona.LastName}",
                PersonaDocumentNumber = a.Persona.DocumentNumber ?? string.Empty,
                GroupId = a.GroupId,
                GroupName = a.Group.Name,
                AttendanceType = (int)a.AttendanceType,
                Timestamp = a.Timestamp,
                ApprovalReason = a.ApprovalReason,
                CreatedAt = a.Created.DateTime,
                GeoLat = a.GeoLat,
                GeoLng = a.GeoLng,
                IsGeoValid = a.IsGeoValid
            })
            .PaginatedListAsync(request.PageNumber, request.PageSize);
    }
}
