using CleanArchitecture.Domain.Enums;

namespace CleanArchitecture.Application.Tenants.Dtos;

public class UpdateTenantDto
{
    public string Name { get; set; } = string.Empty;
    public IndustryType Industry { get; set; }
    public string Timezone { get; set; } = string.Empty;
    public int MaxUsers { get; set; }
    public int MaxPersons { get; set; }
    public bool IsActive { get; set; }

    // Overtime policy
    public bool? OvertimeEnabled { get; set; }
    public int? OvertimeRoundingMinutes { get; set; }
    public OvertimeRoundingMode? OvertimeRoundingMode { get; set; }
    public int? OvertimeMinimumMinutes { get; set; }
    public bool? OvertimeRequiresApproval { get; set; }
    public int? OvertimeAutoApproveThresholdMinutes { get; set; }
    public OvertimePaymentMode? OvertimePaymentMode { get; set; }
}
