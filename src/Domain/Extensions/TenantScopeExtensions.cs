using CleanArchitecture.Domain.Enums;

namespace CleanArchitecture.Domain.Extensions;

public static class TenantScopeExtensions
{
    public static string ToStringValue(this TenantScope scope)
    {
        return scope switch
        {
            TenantScope.Self => "SELF",
            TenantScope.Group => "GROUP",
            TenantScope.Tenant => "TENANT", 
            TenantScope.Global => "GLOBAL",
            _ => throw new ArgumentOutOfRangeException(nameof(scope))
        };
    }
    
    public static TenantScope FromString(string scopeString)
    {
        return scopeString?.ToUpper() switch
        {
            "SELF" => TenantScope.Self,
            "GROUP" => TenantScope.Group,
            "TENANT" => TenantScope.Tenant,
            "GLOBAL" => TenantScope.Global,
            _ => throw new ArgumentException($"Invalid tenant scope: {scopeString}")
        };
    }
    
    public static bool IsMorePermissive(this TenantScope requested, TenantScope current)
    {
        return (int)requested > (int)current;
    }
    
    public static string[] GetAllValues()
    {
        return Enum.GetValues<TenantScope>()
            .Select(s => s.ToStringValue())
            .ToArray();
    }
    
    public static string GetDescription(this TenantScope scope)
    {
        return scope switch
        {
            TenantScope.Self => "Solo puede actuar sobre sí mismo",
            TenantScope.Group => "Puede actuar sobre su grupo",
            TenantScope.Tenant => "Puede actuar sobre todo el tenant",
            TenantScope.Global => "Puede actuar globalmente",
            _ => string.Empty
        };
    }
}
