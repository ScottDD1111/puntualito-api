namespace CleanArchitecture.Application.Modes.Dtos;

public class ModeDto
{
    public int ModeId { get; set; }
    public string ModeKey { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public bool IsSystemMode { get; set; }
    public bool IsActive { get; set; }
}
