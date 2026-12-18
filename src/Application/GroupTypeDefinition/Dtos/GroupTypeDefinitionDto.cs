
public class GroupTypeDefinitionDto
{
    public Guid GroupTypeDefinitionId { get; set; }
    public Guid TenantId { get; set; }
    public string TypeKey { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? Color { get; set; }
    public string? Icon { get; set; }
    public bool IsSystemDefault { get; set; }
    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; }
    public int GroupCount { get; set; } // Cuántos grupos usan este tipo
}
