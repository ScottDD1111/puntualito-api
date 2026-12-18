using CleanArchitecture.Domain.Enums;

namespace CleanArchitecture.Application.Tenants.Dtos;

public class TenantListDto
{
    public Guid TenantId { get; set; }
    public string TenantCode { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public IndustryType Industry { get; set; }
    public bool IsActive { get; set; }
    public int MaxUsers { get; set; }
    public int MaxPersons { get; set; }
    public int EnabledModesCount { get; set; }
    public DateTime Created { get; set; }
}
