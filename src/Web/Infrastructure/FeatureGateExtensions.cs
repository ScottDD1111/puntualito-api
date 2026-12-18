using CleanArchitecture.Application.Common.Exceptions;
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Domain.Enums;

namespace CleanArchitecture.Web.Infrastructure;

/// <summary>
/// Gate de feature flags a nivel HTTP. Contrato: docs/07-contrato-feature-flags.md
/// (carpeta padre).
///
/// Complementa a <c>FeatureFlagBehaviour</c>, que solo ve lo que pasa por MediatR. Este
/// filtro cubre las rutas que no lo hacen —la API publica, los webhooks y cualquier
/// handler que use IApplicationDbContext directo— y ademas corta antes de instanciar el
/// handler.
///
/// En la practica es la pieza que mas superficie cierra por linea escrita: una llamada
/// sobre un grupo protege todas sus rutas de una vez.
/// </summary>
public static class FeatureGateExtensions
{
    /// <summary>
    /// Exige que la empresa del usuario autenticado tenga la feature habilitada.
    ///
    /// Es generico sobre <see cref="IEndpointConventionBuilder"/> a proposito, asi la
    /// misma llamada sirve para un grupo entero (<c>RouteGroupBuilder</c>) y para una
    /// ruta sola (<c>RouteHandlerBuilder</c>), sin dos metodos que puedan divergir.
    ///
    /// Para exigir varias features se encadena: <c>.RequireFeature(A).RequireFeature(B)</c>.
    /// Los filtros se acumulan, asi que la semantica es AND, igual que el behaviour.
    ///
    /// <example>
    /// <code>
    /// // Un grupo entero
    /// var authGroup = app.MapGroup(this)
    ///     .RequireAuthorization()
    ///     .RequireFeature(TenantFeature.LaborCosts);
    ///
    /// // Una ruta sola
    /// app.MapGet("/algo", Handler)
    ///    .RequireFeature(TenantFeature.DirectorRole);
    /// </code>
    /// </example>
    /// </summary>
    public static TBuilder RequireFeature<TBuilder>(this TBuilder builder, TenantFeature feature)
        where TBuilder : IEndpointConventionBuilder
    {
        builder.AddEndpointFilter(async (context, next) =>
        {
            // Se resuelve del scope del request, no por constructor: el filtro se
            // registra una vez al armar las rutas y IFeatureFlagService es Scoped.
            var featureFlags = context.HttpContext.RequestServices
                .GetRequiredService<IFeatureFlagService>();

            var enabled = await featureFlags.IsEnabledForCurrentUserAsync(
                feature, context.HttpContext.RequestAborted);

            if (!enabled)
            {
                // Se LANZA en vez de devolver un Results.Json con el 403 armado a mano.
                // Asi la forma de la respuesta vive en un solo lugar
                // (CustomExceptionHandler.HandleFeatureDisabledException) y no puede
                // divergir de la que devuelve el behaviour de MediatR. El costo de la
                // excepcion es irrelevante en un camino de rechazo.
                throw new FeatureDisabledException(feature);
            }

            return await next(context);
        });

        return builder;
    }
}
