namespace CleanArchitecture.Application.Features.Roles.Commands.CreateCustomRole;

public class CreateCustomRoleDto
{
    public int RoleId { get; set; }
    public string RoleKey { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public int RoleLevel { get; set; }
    public string TenantScope { get; set; } = string.Empty;
    public bool IsCustomRole { get; set; }
    public string CreatedByRoleKey { get; set; } = string.Empty;
    public DateTime? ExpiresAt { get; set; }
    public DateTime CreatedAt { get; set; }
}
