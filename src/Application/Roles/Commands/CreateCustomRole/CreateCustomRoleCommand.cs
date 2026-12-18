using CleanArchitecture.Domain.Enums;
using MediatR;

namespace CleanArchitecture.Application.Features.Roles.Commands.CreateCustomRole;

public class CreateCustomRoleCommand : IRequest<CreateCustomRoleResult>
{
    public string RoleKey { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public int RoleLevel { get; set; }
    public TenantScope TenantScope { get; set; } = TenantScope.Tenant;
    
    // Permisos específicos (limitados por el rol del usuario actual)
    public bool CanManageUsers { get; set; } = false;
    public bool CanManageGroups { get; set; } = false;
    public bool CanViewAllData { get; set; } = false;
    public bool CanManageGeoSettings { get; set; } = false;
    public bool CanManageBiometricSettings { get; set; } = false;
    public bool CanViewAuditLogs { get; set; } = false;
    
    // Opcional: para roles temporales
    public DateTime? ExpiresAt { get; set; }
}
