using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Personas.Dtos;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Application.Tenants.Queries.GetMyTenantFeatures;

/// <summary>
/// Los feature flags de la empresa del usuario autenticado.
///
/// Existe para que el cliente pueda refrescar los flags SIN volver a loguearse: cuando
/// nosotros prendemos un interruptor, el admin recarga el panel y la feature tiene que
/// aparecer. Si los flags vivieran solo en la respuesta del login, haria falta cerrar
/// sesion y volver a entrar.
///
/// Contrato: docs/07-contrato-feature-flags.md (carpeta padre).
/// </summary>
public record GetMyTenantFeaturesQuery : IRequest<TenantFeaturesDto>;

public class GetMyTenantFeaturesQueryHandler
    : IRequestHandler<GetMyTenantFeaturesQuery, TenantFeaturesDto>
{
    private readonly IApplicationDbContext _context;
    private readonly ICurrentUserService _currentUser;

    public GetMyTenantFeaturesQueryHandler(
        IApplicationDbContext context,
        ICurrentUserService currentUser)
    {
        _context = context;
        _currentUser = currentUser;
    }

    public async Task<TenantFeaturesDto> Handle(
        GetMyTenantFeaturesQuery request,
        CancellationToken cancellationToken)
    {
        var tenantId = _currentUser.TenantId;

        // Sin tenant (un SUPER_ADMIN) o tenant inexistente: los defaults de v1.
        // No se lanza: este endpoint solo informa, y devolver los defaults es mas util
        // para el cliente que un error que lo deje sin saber que mostrar.
        if (tenantId is null)
        {
            return TenantFeaturesDto.V1Defaults();
        }

        var tenant = await _context.Tenants
            .AsNoTracking()
            .FirstOrDefaultAsync(t => t.TenantId == tenantId.Value, cancellationToken);

        return tenant is not null
            ? TenantFeaturesDto.From(tenant)
            : TenantFeaturesDto.V1Defaults();
    }
}
