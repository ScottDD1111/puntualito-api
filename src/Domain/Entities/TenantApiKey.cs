namespace CleanArchitecture.Domain.Entities;

public class TenantApiKey
{
    public Guid TenantApiKeyId { get; set; }
    public Guid TenantId { get; set; }
    public string KeyHash { get; set; } = string.Empty;
    public string KeyPrefix { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Scopes { get; set; } = "[]";
    public bool IsActive { get; set; } = true;
    public DateTime? ExpiresAt { get; set; }
    public string? AllowedIps { get; set; }
    public DateTime? LastUsedAt { get; set; }
    public string? LastUsedIp { get; set; }
    public DateTime CreatedAt { get; set; }
    public Guid CreatedByPersonaId { get; set; }
    public DateTime? RevokedAt { get; set; }
    public Guid? RevokedByPersonaId { get; set; }

    // Navigation
    public virtual Tenant Tenant { get; set; } = null!;
}
