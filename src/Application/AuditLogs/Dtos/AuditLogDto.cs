namespace CleanArchitecture.Application.AuditLogs.Dtos;

public class AuditLogDto
{
    public Guid LogId { get; set; }
    public Guid TenantId { get; set; }
    public string? TenantName { get; set; }
    
    public Guid? UserId { get; set; }
    public string? UserEmail { get; set; }
    public string? UserFullName { get; set; }
    
    public Guid? PersonId { get; set; }
    public string? PersonFullName { get; set; }
    
    public string LogLevel { get; set; } = string.Empty; // "Info", "Warning", "Error", "Critical"
    public string EventType { get; set; } = string.Empty; // "Business", "Security", "System"
    public bool Success { get; set; }
    public int? DurationMs { get; set; }
    
    public string Action { get; set; } = string.Empty;
    public string EntityType { get; set; } = string.Empty;
    public Guid? EntityId { get; set; }
    
    public string? ErrorMessage { get; set; } // Parseado desde AdditionalData si hay error
    public string IpAddress { get; set; } = string.Empty;
    public DateTime Timestamp { get; set; }
}

public class AuditLogDetailsDto : AuditLogDto
{
    public string? OldValues { get; set; }
    public string? NewValues { get; set; }
    public string? AdditionalData { get; set; }
    public string? UserAgent { get; set; }
}

public class PaginatedAuditLogsDto
{
    public List<AuditLogDto> Items { get; set; } = new();
    public int TotalCount { get; set; }
    public int Page { get; set; }
    public int PageSize { get; set; }
    public int TotalPages => (int)Math.Ceiling(TotalCount / (double)PageSize);
}
