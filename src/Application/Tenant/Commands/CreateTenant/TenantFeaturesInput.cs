namespace CleanArchitecture.Application.Tenants.Commands.CreateTenant;

/// <summary>
/// Los 7 feature flags elegidos al dar de alta una empresa.
///
/// Contrato CONGELADO: docs/07-contrato-feature-flags.md (carpeta padre), seccion 11.
///
/// Las claves JSON son las MISMAS 7 del resto del contrato (camelCase de la columna, sin
/// el sufijo "Enabled"). No se renombra ninguna: el frontend y el movil leen estos mismos
/// nombres, y una clave mal escrita no tira error — se lee undefined y cae al default en
/// silencio, que es el modo de falla que el contrato existe para evitar.
///
/// POR QUE LOS DEFAULTS ESTAN ACA Y NO SON `default(bool)`:
/// omitir una clave tiene que escribir el default del contrato, no `false`. Si estas
/// propiedades no tuvieran inicializador, una empresa creada con
/// {"features": {"publicApi": true}} naceria SIN costos laborales, porque LaborCosts
/// caeria al default de C#. Serian empresas sin su unica feature prendida, en silencio.
///
/// Este objeto es OPCIONAL en el request. Si no viene, el handler aplica estos mismos
/// valores. Y solo un SUPER_ADMIN puede mandarlo: ver CreateTenantCommandHandler.
/// </summary>
public record TenantFeaturesInput
{
    public bool LaborCosts { get; init; } = true;
    public bool FacialRecognition { get; init; }
    public bool SupervisorMode { get; init; }
    public bool BiometricDevices { get; init; }
    public bool OvertimeApprovalWorkflow { get; init; }
    public bool DirectorRole { get; init; }
    public bool PublicApi { get; init; }

    /// <summary>
    /// Los defaults de la seccion 1 del contrato: laborCosts prendido, los otros seis
    /// apagados. Es lo que se aplica cuando el request no trae el objeto.
    /// </summary>
    public static TenantFeaturesInput Defaults() => new();
}
