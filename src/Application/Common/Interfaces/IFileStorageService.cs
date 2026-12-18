using CleanArchitecture.Application.Common.Models;

namespace CleanArchitecture.Application.Common.Interfaces;

public interface IFileStorageService
{
    Task<FileUploadResult> UploadPhotoAsync(FileUpload file, string tenantId, string personId);
    Task<bool> DeletePhotoAsync(string photoUrl);
    Task<FileInfo?> GetFileInfoAsync(string photoUrl);

    Task<string?> GetFileAsBase64Async(string photoUrl, CancellationToken cancellationToken = default);
    Task<byte[]?> GetFileAsBytesAsync(string photoUrl, CancellationToken cancellationToken = default);
}
public class FileUploadResult
{
    public bool IsSuccess { get; set; }
    public string ErrorMessage { get; set; } = string.Empty;
    public string PhotoUrl { get; set; } = string.Empty;
    public string ThumbnailUrl { get; set; } = string.Empty;
    public string FileHash { get; set; } = string.Empty;
    public long FileSizeBytes { get; set; }
}
