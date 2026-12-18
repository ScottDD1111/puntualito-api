using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Common.Seguridad;
using CleanArchitecture.Application.Common.Exceptions;
using CleanArchitecture.Domain.Entities;

namespace CleanArchitecture.Application.Features.Groups.Queries.GetGroupConfig;

public record GetGroupConfigQuery(Guid GroupId) : IRequest<GroupModeConfigDto>;

public class GetGroupConfigQueryHandler : IRequestHandler<GetGroupConfigQuery, GroupModeConfigDto>
{
    private readonly IApplicationDbContext _context;
    private readonly IGroupModeService _groupModeService;
    private readonly ITenantContextService _tenantContext;
    private readonly IUser _currentUser;
    private readonly IRolePermissionService _roles;

    public GetGroupConfigQueryHandler(
        IApplicationDbContext context,
        IGroupModeService groupModeService,
        ITenantContextService tenantContext,
        IUser currentUser,
        IRolePermissionService roles)
    {
        _context = context;
        _groupModeService = groupModeService;
        _tenantContext = tenantContext;
        _currentUser = currentUser;
        _roles = roles;
    }

    public async Task<GroupModeConfigDto> Handle(GetGroupConfigQuery request, CancellationToken cancellationToken)
    {
        // null = SUPER_ADMIN (ve todas); para el resto, su empresa.
        var alcance = await AlcanceDeEmpresa.DeQuienPreguntaAsync(_currentUser, _tenantContext, _roles);

        // Verificar que el grupo existe EN SU EMPRESA
        var groupExists = await _context.Groups
            .AnyAsync(g => g.GroupId == request.GroupId
                           && (alcance == null || g.TenantId == alcance), cancellationToken);

        if (!groupExists)
        {
            throw new NotFoundException(nameof(Group), request.GroupId.ToString());
        }

        // Obtener configuración del grupo
        var config = await _groupModeService.GetGroupConfigAsync(request.GroupId, cancellationToken);

        return config;
    }
}
