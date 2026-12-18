using CleanArchitecture.Domain.Enums;

namespace CleanArchitecture.Application.Common.Exceptions;

/// <summary>
/// La empresa no tiene habilitada la feature que la operacion necesita.
///
/// Se traduce a un 403 con code <c>FEATURE_DISABLED</c>, deliberadamente distinguible de
/// un 403 por permisos: el cliente tiene que poder diferenciar "no te alcanza el rol" de
/// "tu empresa no contrato esto".
///
/// El mensaje es apto para mostrarse al usuario final y no expone nada del esquema.
/// </summary>
public class FeatureDisabledException : Exception
{
    public FeatureDisabledException(TenantFeature feature)
        : base("Esta funcionalidad no esta habilitada para su organizacion.")
    {
        Feature = feature;
    }

    /// <summary>Que feature falto. Util para el log, no se expone en la respuesta.</summary>
    public TenantFeature Feature { get; }
}
