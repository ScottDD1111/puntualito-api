using CleanArchitecture.Domain.Enums;

namespace CleanArchitecture.Application.Tenants.Commands.CreateTenant;

public record CreateTenantCommand : IRequest<CreateTenantResult>
{
    // Propiedades básicas del Tenant
    public string TenantCode { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public IndustryType Industry { get; init; } = IndustryType.Services;
    public string Timezone { get; init; } = "UTC";
    public int MaxUsers { get; init; } = 100;
    public int MaxPersons { get; init; } = 500;
    public bool IsActive { get; init; } = true;

    // Configuración del usuario administrador
    public string AdminEmail { get; init; } = string.Empty;
    public string AdminFirstName { get; init; } = string.Empty;
    public string AdminLastName { get; init; } = string.Empty;
    public string AdminPassword { get; init; } = string.Empty;

    // Modos habilitados
    public List<string> EnabledModes { get; init; } = new() { "SELF_SERVICE" };

    // Feature flags elegidos al crear. OPCIONAL.
    // Si no viene, se aplican los defaults del contrato (laborCosts prendido, el resto
    // apagado). Solo un SUPER_ADMIN puede mandarlo: el alta es un endpoint anonimo, y sin
    // ese gate cualquiera se autoprovisionaria una empresa con las 7 features prendidas.
    // Contrato: docs/07-contrato-feature-flags.md, seccion 11.
    public TenantFeaturesInput? Features { get; init; }

    // Configuraciones del Tenant (opcionales - usa defaults si no se especifican)
    public TenantBiometricSettingsDto? BiometricSettings { get; init; }
    public TenantGeolocationSettingsDto? GeolocationSettings { get; init; }
    public Dictionary<string, TenantModeSettingsDto>? ModeSettings { get; init; }
}
