namespace CleanArchitecture.Application.Common.Models;

/// <summary>
/// Resultado del upload de una foto
/// </summary>
public class PhotoUploadResult
{
    public string PhotoUrl { get; set; } = string.Empty;
    public string ThumbnailUrl { get; set; } = string.Empty;
    public long FileSizeBytes { get; set; }
    public string Format { get; set; } = string.Empty;
    public int Width { get; set; }
    public int Height { get; set; }
    public DateTime UploadedAt { get; set; } = DateTime.UtcNow;

    public static PhotoUploadResult Success(string photoUrl, string thumbnailUrl, long fileSizeBytes, string format, int width, int height)
    {
        return new PhotoUploadResult
        {
            PhotoUrl = photoUrl,
            ThumbnailUrl = thumbnailUrl,
            FileSizeBytes = fileSizeBytes,
            Format = format,
            Width = width,
            Height = height
        };
    }
}

/// <summary>
/// Resultado de validación de foto
/// </summary>
public class ValidationResult
{
    public bool IsValid { get; set; }
    public string ErrorMessage { get; set; } = string.Empty;
    public List<string> Errors { get; set; } = new();

    public static ValidationResult Success()
    {
        return new ValidationResult { IsValid = true };
    }

    public static ValidationResult Fail(string errorMessage)
    {
        return new ValidationResult
        {
            IsValid = false,
            ErrorMessage = errorMessage,
            Errors = new List<string> { errorMessage }
        };
    }

    public static ValidationResult Fail(List<string> errors)
    {
        return new ValidationResult
        {
            IsValid = false,
            ErrorMessage = string.Join("; ", errors),
            Errors = errors
        };
    }
}

/// <summary>
/// Configuración para validación de fotos
/// </summary>
public static class PhotoValidationSettings
{
    public const int MaxSizeBytes = 5 * 1024 * 1024; // 5MB
    public const int MinWidth = 50;   // ← Cambiar de 200 a 50
    public const int MinHeight = 50;  // ← Cambiar de 200 a 50
    public const int MaxWidth = 4096;
    public const int MaxHeight = 4096;
    public const int ThumbnailSize = 150;
    public static readonly string[] AllowedFormats = { "JPEG", "PNG" };
    public static readonly string[] AllowedMimeTypes = { "image/jpeg", "image/png" };
}
