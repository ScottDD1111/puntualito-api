using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Groups.Dtos;
using CleanArchitecture.Domain.Enums;
using MediatR;

namespace CleanArchitecture.Application.Groups.Queries.GetGroupPersonProfiles;

public class GetGroupPersonProfilesQuery : IRequest<GroupPersonProfilesResult>
{
    public Guid GroupId { get; set; }
    public Guid RequestingUserId { get; set; } // From JWT claims
}

public class GetGroupPersonProfilesQueryHandler
    : IRequestHandler<GetGroupPersonProfilesQuery, GroupPersonProfilesResult>
{
    private readonly IApplicationDbContext _context;
    private readonly IRolePermissionService _rolePermissionService;
    private readonly IAppLogger _logger;
    private readonly IFirmaDeFotos _firma;

    public GetGroupPersonProfilesQueryHandler(
        IApplicationDbContext context,
        IRolePermissionService rolePermissionService,
        IAppLogger logger,
        IFirmaDeFotos firma)
    {
        _context = context;
        _rolePermissionService = rolePermissionService;
        _logger = logger;
        _firma = firma;
    }

    public async Task<GroupPersonProfilesResult> Handle(
        GetGroupPersonProfilesQuery request,
        CancellationToken cancellationToken)
    {
        try
        {
            _logger.LogInformation(
                "Getting person profiles for Group {GroupId} by User {UserId}",
                typeof(GetGroupPersonProfilesQueryHandler),
                request.GroupId,
                request.RequestingUserId);

            // 1. Verificar que el grupo existe y está activo
            var group = await _context.Groups
                .FirstOrDefaultAsync(g => g.GroupId == request.GroupId && g.IsActive,
                cancellationToken);

            if (group == null)
            {
                return GroupPersonProfilesResult.Failure("Grupo no encontrado o inactivo");
            }

            // 2. VALIDACIÓN CRÍTICA: Verificar permisos de acceso
            var isLeader = await _rolePermissionService.IsLeaderRoleAsync(request.RequestingUserId);
            var isSuperAdmin = await _rolePermissionService.HasRoleAsync(request.RequestingUserId, "SUPER_ADMIN");
            var isAdmin = await _rolePermissionService.HasRoleAsync(request.RequestingUserId, "ADMIN");

            // Verificar que tiene al menos uno de los roles permitidos
            if (!isLeader && !isSuperAdmin && !isAdmin)
            {
                _logger.LogWarning(
                    "User {UserId} attempted to access group profiles without required role (LEADER/ADMIN/SUPER_ADMIN)",
                    typeof(GetGroupPersonProfilesQueryHandler),
                    request.RequestingUserId);
                return GroupPersonProfilesResult.Failure("Acceso denegado: Se requiere rol LEADER, ADMIN o SUPER_ADMIN");
            }

            // 3. VALIDACIÓN ESPECÍFICA: Solo LEADERs necesitan verificar ownership del grupo
            if (isLeader && !isSuperAdmin && !isAdmin)
            {
                if (group.LeaderPersonaId != request.RequestingUserId)
                {
                    _logger.LogWarning(
                        "LEADER {UserId} attempted to access Group {GroupId} but is not the assigned leader. Group leader is {LeaderPersonaId}",
                        typeof(GetGroupPersonProfilesQueryHandler), 
                        request.RequestingUserId,
                        request.GroupId,
                        group.LeaderPersonaId ?? Guid.Empty);
                    return GroupPersonProfilesResult.Failure("Acceso denegado: No eres el líder de este grupo");
                }
            }

            // SUPER_ADMIN y ADMIN pueden acceder a cualquier grupo (sin restricción de ownership)
            if (isSuperAdmin)
            {
                _logger.LogInformation(
                    "SUPER_ADMIN {UserId} accessing Group {GroupId} with global privileges",
                    typeof(GetGroupPersonProfilesQueryHandler),
                    request.RequestingUserId,
                    request.GroupId);
            }
            else if (isAdmin)
            {
                _logger.LogInformation(
                    "ADMIN {UserId} accessing Group {GroupId} within same tenant",
                    typeof(GetGroupPersonProfilesQueryHandler),
                    request.RequestingUserId,
                    request.GroupId);
            }

            // 4. VALIDACIÓN DE TENANT: Verificar acceso al tenant del grupo
            var canAccessTenant = await _rolePermissionService.CanAccessTenantAsync(
                request.RequestingUserId,
                group.TenantId);

            if (!canAccessTenant)
            {
                _logger.LogWarning(
                    "User {UserId} attempted to access Group {GroupId} from different tenant {TenantId}",
                    typeof(GetGroupPersonProfilesQueryHandler),
                    request.RequestingUserId,
                    request.GroupId,
                    group.TenantId);
                return GroupPersonProfilesResult.Failure("Acceso denegado: Grupo de diferente organización");
            }

            // 5. Obtener todas las personas del grupo con datos de enrollment
            var persons = await _context.Personas
                .Where(p => p.GroupId == request.GroupId && p.IsActive)
                .OrderBy(p => p.FirstName)
                .ThenBy(p => p.LastName)
                .Select(p => new PersonProfileDto
                {
                    PersonId = p.PersonaId,
                    DocumentNumber = p.DocumentNumber ?? string.Empty,
                    FirstName = p.FirstName,
                    LastName = p.LastName,
                    Position = p.Position,
                    IsActive = p.IsActive,
                    IsEnrolled = p.EnrollmentStatus == EnrollmentStatus.Enrolled, 
                    ProfilePhotoUrl = p.ProfilePhotoUrl,
                    ThumbnailUrl = p.ThumbnailUrl,
                    EnrolledAt = p.EnrolledAt,
                    EnrollmentMethod = p.EnrollmentMethod,
                    PhotoFileHash = p.PhotoFileHash
                })
                .ToListAsync(cancellationToken);

            // Firmadas despues de materializar: adentro del Select, EF traduce a SQL.
            foreach (var persona in persons)
            {
                persona.ProfilePhotoUrl = _firma.Firmar(persona.ProfilePhotoUrl);
                persona.ThumbnailUrl = _firma.Firmar(persona.ThumbnailUrl);
            }

            _logger.LogInformation(
                "Successfully retrieved {Count} person profiles for Group {GroupId}",
                typeof(GetGroupPersonProfilesQueryHandler),
                persons.Count,
                request.GroupId);

            return GroupPersonProfilesResult.Success(persons);
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Error getting person profiles for Group {GroupId} by User {UserId}",
                typeof(GetGroupPersonProfilesQueryHandler),
                request.GroupId,
                request.RequestingUserId);

            return GroupPersonProfilesResult.Failure("Error interno del servidor");
        }
    }
}
