public class GroupSummaryDto
{
    public Guid GroupId { get; set; }
    public Guid TenantId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string GroupType { get; set; } = string.Empty;

    public Guid? ParentGroupId { get; set; }
    public string? ParentGroupName { get; set; }

    public Guid? LeaderPersonaId { get; set; }
    public string? LeaderFullName { get; set; }
    public string? LeaderEmail { get; set; }

    public bool IsActive { get; set; }
    public int PersonCount { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}
