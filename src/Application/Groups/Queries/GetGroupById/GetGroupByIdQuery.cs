using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Common.Seguridad;
using CleanArchitecture.Application.GroupLocations.Dtos;
using CleanArchitecture.Domain.Entities;

namespace CleanArchitecture.Application.Features.Groups.Queries.GetGroupById;

public record GetGroupByIdQuery(Guid Id) : IRequest<GroupDetailsDto>;

public class GetGroupByIdQueryHandler : IRequestHandler<GetGroupByIdQuery, GroupDetailsDto>
{
    private readonly IApplicationDbContext _context;
    private readonly IGroupModeService _groupModeService;  // ⭐ NUEVO
    private readonly ITenantContextService _tenantContext;
    private readonly IUser _currentUser;
    private readonly IRolePermissionService _roles;

    public GetGroupByIdQueryHandler(
        IApplicationDbContext context,
        IGroupModeService groupModeService,  // ⭐ NUEVO
        ITenantContextService tenantContext,
        IUser currentUser,
        IRolePermissionService roles)
    {
        _context = context;
        _groupModeService = groupModeService;  // ⭐ NUEVO
        _tenantContext = tenantContext;
        _currentUser = currentUser;
        _roles = roles;
    }

    public async Task<GroupDetailsDto> Handle(GetGroupByIdQuery request, CancellationToken cancellationToken)
    {
        // null = SUPER_ADMIN (ve todas); para el resto, su empresa.
        var alcance = await AlcanceDeEmpresa.DeQuienPreguntaAsync(_currentUser, _tenantContext, _roles);

        var group = await _context.Groups
            .Include(g => g.Mode)  // ⭐ NUEVO: Incluir información del modo
            .Where(g => g.GroupId == request.Id
                        && (alcance == null || g.TenantId == alcance))
            .FirstOrDefaultAsync(cancellationToken);

        if (group == null)
        {
            throw new NotFoundException(nameof(Group), request.Id.ToString());
        }

        // ⭐ NUEVO: Obtener configuración del modo del grupo
        var groupConfig = await _groupModeService.GetGroupConfigAsync(request.Id, cancellationToken);

        // Obtener grupo padre si existe
        Group? parentGroup = null;
        if (group.ParentGroupId.HasValue)
        {
            parentGroup = await _context.Groups
                .Where(g => g.GroupId == group.ParentGroupId)
                .FirstOrDefaultAsync(cancellationToken);
        }

        // NUEVO: Obtener el director del grupo (requerido)
        var director = await _context.Personas
            .Where(u => u.PersonaId == group.DirectorPersonaId)
            .FirstOrDefaultAsync(cancellationToken);

        if (director == null)
        {
            throw new NotFoundException(nameof(Persona), group.DirectorPersonaId.ToString());
        }

        // Obtener el líder del grupo si existe
        Persona? leader = null;
        if (group.LeaderPersonaId.HasValue)
        {
            leader = await _context.Personas
                .Where(u => u.PersonaId == group.LeaderPersonaId)
                .FirstOrDefaultAsync(cancellationToken);
        }

        // Obtener el tipo de grupo
        var groupType = await _context.GroupTypeDefinitions
            .Where(gt => gt.GroupTypeDefinitionId == group.GroupTypeDefinitionId)
            .FirstOrDefaultAsync(cancellationToken);

        // Contar personas activas en el grupo (solo el conteo, no cargar todas)
        var personCount = await _context.Personas
            .CountAsync(p => p.GroupId == request.Id && p.IsActive, cancellationToken);

        // Obtener ubicaciones del grupo
        var locations = await _context.GroupLocations
            .Where(l => l.GroupId == request.Id)
            .OrderByDescending(l => l.IsDefault)
            .ThenBy(l => l.Name)
            .Select(l => new GroupLocationDto
            {
                LocationId = l.LocationId,
                GroupId = l.GroupId,
                Name = l.Name,
                Description = l.Description,
                Latitude = l.Latitude,
                Longitude = l.Longitude,
                RadiusMeters = l.RadiusMeters,
                IsActive = l.IsActive,
                IsDefault = l.IsDefault,
                CreatedAt = l.Created,
                LastModifiedAt = l.LastModified
            })
            .ToListAsync(cancellationToken);

        return new GroupDetailsDto
        {
            CreatedAt = group.Created.DateTime,
            GroupId = group.GroupId,
            TenantId = group.TenantId,
            Name = group.Name,
            GroupTypeDefinitionId = group.GroupTypeDefinitionId,
            GroupTypeName = groupType?.DisplayName,
            ParentGroupId = group.ParentGroupId,
            ParentGroupName = parentGroup?.Name,

            // NUEVO: Campos del director
            DirectorPersonaId = group.DirectorPersonaId,
            DirectorFullName = $"{director.FirstName} {director.LastName}".Trim(),
            DirectorEmail = director.Email ?? string.Empty,

            // Campos del líder (opcional)
            LeaderPersonaId = group.LeaderPersonaId,
            LeaderFullName = leader != null ? $"{leader.FirstName} {leader.LastName}".Trim() : null,
            LeaderEmail = leader?.Email,

            // ⭐ NUEVO: Campos del modo del grupo
            ModeKey = groupConfig.GroupMode,
            ModeName = groupConfig.GroupModeName,

            IsActive = group.IsActive,
            PersonCount = personCount,
            Locations = locations
        };
    }
}
