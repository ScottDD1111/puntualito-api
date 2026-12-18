namespace CleanArchitecture.Domain.Entities;

public class ApiKeyUsageLog
{
    public Guid Id { get; set; }
    public Guid TenantApiKeyId { get; set; }
    public string Endpoint { get; set; } = string.Empty;
    public string Method { get; set; } = string.Empty;
    public int StatusCode { get; set; }
    public string IpAddress { get; set; } = string.Empty;
    public DateTime Timestamp { get; set; }
    public int ResponseTimeMs { get; set; }

    // Navigation
    public virtual TenantApiKey TenantApiKey { get; set; } = null!;
}
