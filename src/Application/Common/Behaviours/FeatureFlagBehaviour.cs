using System.Reflection;
using CleanArchitecture.Application.Common.Exceptions;
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Common.Security;

namespace CleanArchitecture.Application.Common.Behaviours;

/// <summary>
/// Rechaza los commands y queries marcados con <see cref="RequiresFeatureAttribute"/>
/// cuando la empresa no tiene esa feature prendida.
///
/// Va registrado DESPUES de AuthorizationBehaviour y ANTES de ValidationBehaviour:
/// primero se sabe quien es el usuario (de ahi sale el tenant), y no tiene sentido
/// validar el payload de una operacion que la empresa no puede ejecutar.
///
/// Un request sin el atributo no consulta nada: el costo para el 99% del pipeline es una
/// lectura de metadata reflejada, sin ir a la base.
/// </summary>
public class FeatureFlagBehaviour<TRequest, TResponse>(
    IFeatureFlagService featureFlags) : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        var required = request.GetType()
            .GetCustomAttributes<RequiresFeatureAttribute>()
            .ToArray();

        if (required.Length == 0)
        {
            return await next();
        }

        // Semantica AND: si el request declara varias features, se exigen todas.
        foreach (var attribute in required)
        {
            var enabled = await featureFlags.IsEnabledForCurrentUserAsync(
                attribute.Feature, cancellationToken);

            if (!enabled)
            {
                throw new FeatureDisabledException(attribute.Feature);
            }
        }

        return await next();
    }
}
