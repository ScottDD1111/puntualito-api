namespace CleanArchitecture.Application.Common.Models;

public class FileUpload
{
    public string FileName { get; set; } = string.Empty;
    public Stream Stream { get; set; } = null!;
    public string ContentType { get; set; } = string.Empty;
    public long Length { get; set; }
}
