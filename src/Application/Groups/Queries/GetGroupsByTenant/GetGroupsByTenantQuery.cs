using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Domain.Entities;

namespace CleanArchitecture.Application.Features.Groups.Queries.GetGroupsByTenant;

public record GetGroupsByTenantQuery : IRequest<List<GroupDetailsDto>>
{
    public Guid? TenantId { get; init; }
    public bool OnlyActive { get; init; } = true;
    public string? SearchTerm { get; init; }
    public string? SortBy { get; init; } = "Name";
    public string? SortDirection { get; init; } = "ASC";
}

public class GetGroupsByTenantQueryHandler : IRequestHandler<GetGroupsByTenantQuery, List<GroupDetailsDto>>
{
    private readonly IApplicationDbContext _context;
    private readonly IUser _currentUser;
    private readonly IRolePermissionService _permissionService;

    public GetGroupsByTenantQueryHandler(
        IApplicationDbContext context,
        IUser currentUser,
        IRolePermissionService permissionService)
    {
        _context = context;
        _currentUser = currentUser;
        _permissionService = permissionService;
    }

    public async Task<List<GroupDetailsDto>> Handle(GetGroupsByTenantQuery request, CancellationToken cancellationToken)
    {
        // ... (toda la lógica de validación de tenant se mantiene igual) ...

        Guid? targetTenantId = null;

        if (string.IsNullOrEmpty(_currentUser.PersonaId))
        {
            if (!request.TenantId.HasValue)
            {
                throw new ValidationException("TenantId es requerido cuando no está autenticado");
            }
            targetTenantId = request.TenantId.Value;
        }
        else
        {
            if (!Guid.TryParse(_currentUser.PersonaId, out var currentUserGuid))
            {
                throw new UnauthorizedAccessException("ID de usuario inválido");
            }

            var currentUserInfo = await _context.Personas
                .FirstOrDefaultAsync(u => u.PersonaId == currentUserGuid, cancellationToken);

            if (currentUserInfo == null)
            {
                throw new UnauthorizedAccessException("Usuario autenticado no encontrado");
            }

            if (currentUserInfo.TenantId == null)
            {
                if (request.TenantId.HasValue)
                {
                    if (!await _permissionService.HasRoleAsync(currentUserGuid, "SUPER_ADMIN"))
                    {
                        throw new UnauthorizedAccessException("No tiene permisos para consultar grupos de otros tenants");
                    }

                    targetTenantId = request.TenantId.Value;
                }
                else
                {
                    throw new ValidationException("Debe especificar un TenantId para consultar grupos como usuario global");
                }
            }
            else
            {
                if (request.TenantId.HasValue && request.TenantId.Value != currentUserInfo.TenantId.Value)
                {
                    if (!await _permissionService.HasRoleAsync(currentUserGuid, "SUPER_ADMIN"))
                    {
                        throw new UnauthorizedAccessException("No puede consultar grupos de otros tenants");
                    }

                    targetTenantId = request.TenantId.Value;
                }
                else
                {
                    targetTenantId = currentUserInfo.TenantId.Value;
                }
            }
        }

        if (!targetTenantId.HasValue)
        {
            throw new ValidationException("No se pudo determinar el tenant para la consulta");
        }

        var query = _context.Groups
            .Include(g => g.GroupTypeDefinition)
            .Include(g => g.Mode)  
            .Where(g => g.TenantId == targetTenantId.Value)
            .AsQueryable();

        if (request.OnlyActive)
        {
            query = query.Where(g => g.IsActive);
        }

        if (!string.IsNullOrEmpty(request.SearchTerm))
        {
            var searchTerm = request.SearchTerm.ToLower();
            query = query.Where(g => g.Name.ToLower().Contains(searchTerm));
        }

        query = request.SortBy?.ToLower() switch
        {
            "type" => request.SortDirection == "DESC"
                ? query.OrderByDescending(g => g.GroupTypeDefinition!.DisplayName)
                : query.OrderBy(g => g.GroupTypeDefinition!.DisplayName),
            "mode" => request.SortDirection == "DESC"
                ? query.OrderByDescending(g => g.Mode!.Name)
                : query.OrderBy(g => g.Mode!.Name),
            "created" => request.SortDirection == "DESC"
                ? query.OrderByDescending(g => g.Created)
                : query.OrderBy(g => g.Created),
            _ => request.SortDirection == "DESC"
                ? query.OrderByDescending(g => g.Name)
                : query.OrderBy(g => g.Name)
        };

        var groups = await query.ToListAsync(cancellationToken);

        // ✅ NUEVO: Obtener directores (requeridos)
        var directorIds = groups.Select(g => g.DirectorPersonaId)
                               .Distinct()
                               .ToList();

        var directors = await _context.Personas
            .Where(u => directorIds.Contains(u.PersonaId))
            .ToDictionaryAsync(u => u.PersonaId, cancellationToken);

        // Obtener líderes (opcionales)
        var leaderIds = groups.Where(g => g.LeaderPersonaId.HasValue)
                             .Select(g => g.LeaderPersonaId!.Value)
                             .Distinct()
                             .ToList();

        var leaders = new Dictionary<Guid, Persona>();
        if (leaderIds.Count > 0)
        {
            leaders = await _context.Personas
                .Where(u => leaderIds.Contains(u.PersonaId))
                .ToDictionaryAsync(u => u.PersonaId, cancellationToken);
        }

        var modeKeys = groups.Where(g => !string.IsNullOrEmpty(g.ModeKey))
                            .Select(g => g.ModeKey!)
                            .Distinct()
                            .ToList();

        var modes = new Dictionary<string, Mode>();
        if (modeKeys.Count > 0)
        {
            modes = await _context.Modes
                .Where(m => modeKeys.Contains(m.ModeKey))
                .ToDictionaryAsync(m => m.ModeKey, cancellationToken);
        }

        // Resto de la lógica existente...
        var parentGroupIds = groups.Where(g => g.ParentGroupId.HasValue)
                                  .Select(g => g.ParentGroupId!.Value)
                                  .Distinct()
                                  .ToList();

        var parentGroups = new Dictionary<Guid, Group>();
        if (parentGroupIds.Count > 0)
        {
            parentGroups = await _context.Groups
                .Where(g => parentGroupIds.Contains(g.GroupId))
                .ToDictionaryAsync(g => g.GroupId, cancellationToken);
        }

        var groupIds = groups.Select(g => g.GroupId).ToList();
        var personCounts = new Dictionary<Guid, int>();
        if (groupIds.Count > 0)
        {
            personCounts = await _context.Personas
                .Where(p => p.GroupId.HasValue && groupIds.Contains(p.GroupId.Value) && p.IsActive)
                .GroupBy(p => p.GroupId!.Value)
                .ToDictionaryAsync(g => g.Key, g => g.Count(), cancellationToken);
        }

        return groups.Select(g => new GroupDetailsDto
        {
            GroupId = g.GroupId,
            TenantId = g.TenantId,
            Name = g.Name,
            GroupTypeDefinitionId = g.GroupTypeDefinitionId,
            GroupTypeName = g.GroupTypeDefinition?.DisplayName,
            ParentGroupId = g.ParentGroupId,
            ParentGroupName = g.ParentGroupId.HasValue && parentGroups.ContainsKey(g.ParentGroupId.Value)
                ? parentGroups[g.ParentGroupId.Value].Name
                : null,
            // ✅ NUEVO: Campos del director (requerido)
            DirectorPersonaId = g.DirectorPersonaId,
            DirectorFullName = directors.ContainsKey(g.DirectorPersonaId)
                ? $"{directors[g.DirectorPersonaId].FirstName} {directors[g.DirectorPersonaId].LastName}".Trim()
                : "Director no encontrado",
            DirectorEmail = directors.ContainsKey(g.DirectorPersonaId)
                ? directors[g.DirectorPersonaId].Email ?? string.Empty
                : string.Empty,
            LeaderPersonaId = g.LeaderPersonaId,
            LeaderFullName = g.LeaderPersonaId.HasValue && leaders.ContainsKey(g.LeaderPersonaId.Value)
                ? $"{leaders[g.LeaderPersonaId.Value].FirstName} {leaders[g.LeaderPersonaId.Value].LastName}".Trim()
                : null,
            LeaderEmail = g.LeaderPersonaId.HasValue && leaders.ContainsKey(g.LeaderPersonaId.Value)
                ? leaders[g.LeaderPersonaId.Value].Email
                : null,
            ModeKey = g.ModeKey,
            ModeName = !string.IsNullOrEmpty(g.ModeKey) && modes.ContainsKey(g.ModeKey)
                ? modes[g.ModeKey].Name
                : null,
            IsActive = g.IsActive,
            PersonCount = personCounts.GetValueOrDefault(g.GroupId, 0),
            CreatedAt = g.Created.DateTime
        }).ToList();
    }
}
