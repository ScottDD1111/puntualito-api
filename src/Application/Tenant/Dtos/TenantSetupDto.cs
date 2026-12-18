using CleanArchitecture.Domain.Enums;

namespace CleanArchitecture.Application.Tenants.Commands.CreateTenant;

public class TenantSetupDto
{
    public Guid TenantId { get; set; }
    public string TenantCode { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public IndustryType Industry { get; set; }
    public string Timezone { get; set; } = string.Empty;
    public int MaxUsers { get; set; }
    public int MaxPersons { get; set; }
    public bool IsActive { get; set; }
    public List<string> EnabledModes { get; set; } = new();

    /// <summary>
    /// Los 7 feature flags como quedaron escritos. Contrato seccion 11: la respuesta del
    /// alta confirma, para que un flag que no se aplico no pase inadvertido.
    /// </summary>
    public Personas.Dtos.TenantFeaturesDto? Features { get; set; }
    public DateTime CreatedAt { get; set; }
    public AdminUserDto? AdminUser { get; set; }

    // NUEVA PROPIEDAD: Configuraciones aplicadas al tenant
    public TenantSettingsSummaryDto? AppliedSettings { get; set; }
}
