namespace CleanArchitecture.Application.Groups.Dtos;

public class PhotoUploadResultDto
{
    public string FileName { get; set; } = string.Empty;
    public bool IsSuccess { get; set; }
    public string? Message { get; set; }
    public Guid? PersonaId { get; set; }
    public string? PhotoUrl { get; set; }
}
