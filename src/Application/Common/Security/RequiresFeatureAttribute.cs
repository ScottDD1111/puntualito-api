using CleanArchitecture.Domain.Enums;

namespace CleanArchitecture.Application.Common.Security;

/// <summary>
/// Marca un command o query como disponible solo si la empresa tiene la feature prendida.
/// Lo evalua <c>FeatureFlagBehaviour</c> antes de que corra el handler.
///
/// Se puede aplicar mas de una vez: en ese caso se exigen TODAS (semantica AND). El caso
/// real es el reporte de costos de la API publica, que necesita PublicApi y LaborCosts.
///
/// <example>
/// <code>
/// [RequiresFeature(TenantFeature.LaborCosts)]
/// public record GetHourlyRatesQuery : IRequest&lt;...&gt;;
/// </code>
/// </example>
/// </summary>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = true, Inherited = true)]
public class RequiresFeatureAttribute : Attribute
{
    public RequiresFeatureAttribute(TenantFeature feature)
    {
        Feature = feature;
    }

    public TenantFeature Feature { get; }
}
