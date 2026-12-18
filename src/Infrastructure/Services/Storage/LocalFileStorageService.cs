// src/Infrastructure/Services/Storage/LocalFileStorageService.cs
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Common.Models;
using CleanArchitecture.Application.Common.Settings;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.Processing;

namespace CleanArchitecture.Infrastructure.Services.Storage;

/// <summary>
/// Implementación de almacenamiento local en file system
/// </summary>
public class LocalFileStorageService : IPhotoStorageService
{
    private readonly LocalStorageSettings _settings;
    private readonly ILogger<LocalFileStorageService> _logger;
    private readonly string _photosPath;
    private readonly string _thumbnailsPath;

    public LocalFileStorageService(
        IOptions<PhotoStorageSettings> options,
        ILogger<LocalFileStorageService> logger)
    {
        _settings = options.Value.Local;
        _logger = logger;

        // Configurar rutas
        _photosPath = Path.Combine(_settings.BasePath, "photos");
        _thumbnailsPath = Path.Combine(_settings.BasePath, "thumbnails");

        // Crear directorios si no existen
        EnsureDirectoriesExist();
    }

    public async Task<PhotoUploadResult> SavePhotoAsync(string base64Image, string personId, Guid tenantId)
    {
        try
        {
            _logger.LogInformation("Saving photo for person {PersonId} in tenant {TenantId}", personId, tenantId);

            // 1. Validar la imagen
            var validationResult = await ValidatePhotoAsync(base64Image);
            if (!validationResult.IsValid)
            {
                throw new InvalidOperationException($"Invalid photo: {validationResult.ErrorMessage}");
            }

            // 2. Decodificar base64
            var imageBytes = Convert.FromBase64String(base64Image);

            // 3. Procesar imagen con ImageSharp
            using var image = Image.Load(imageBytes);
            if (image == null)
            {
                throw new InvalidOperationException("Could not decode image");
            }

            // 4. Convertir a JPEG si no lo es
            var jpegBytes = ConvertToJpeg(imageBytes);

            // 5. Generar paths
            var tenantPath = Path.Combine(_photosPath, tenantId.ToString());
            var thumbnailTenantPath = Path.Combine(_thumbnailsPath, tenantId.ToString());

            Directory.CreateDirectory(tenantPath);
            Directory.CreateDirectory(thumbnailTenantPath);

            var fileName = $"{personId}.jpg";
            var photoFilePath = Path.Combine(tenantPath, fileName);
            var thumbnailFilePath = Path.Combine(thumbnailTenantPath, fileName);

            // 6. Guardar imagen principal
            await File.WriteAllBytesAsync(photoFilePath, jpegBytes);

            // 7. Generar y guardar thumbnail
            var thumbnailBytes = GenerateThumbnail(imageBytes);
            await File.WriteAllBytesAsync(thumbnailFilePath, thumbnailBytes);

            // 8. Generar URLs relativas
            var photoUrl = $"photos/{tenantId}/{fileName}";
            var thumbnailUrl = $"thumbnails/{tenantId}/{fileName}";

            _logger.LogInformation(
                "Photo saved successfully. Size: {Size} bytes, Dimensions: {Width}x{Height}",
                jpegBytes.Length, image.Width, image.Height);

            return PhotoUploadResult.Success(
                photoUrl,
                thumbnailUrl,
                jpegBytes.Length,
                "JPEG",
                image.Width,
                image.Height);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error saving photo for person {PersonId}", personId);
            throw;
        }
    }

    public Task<Stream> GetPhotoAsync(string photoPath)
    {
        var fullPath = Path.Combine(_settings.BasePath, photoPath);

        if (!File.Exists(fullPath))
        {
            _logger.LogWarning("Photo not found at path: {Path}", fullPath);
            throw new FileNotFoundException($"Photo not found: {photoPath}");
        }

        return Task.FromResult<Stream>(new FileStream(fullPath, FileMode.Open, FileAccess.Read));
    }

    public Task<bool> DeletePhotoAsync(string photoPath)
    {
        try
        {
            var fullPath = Path.Combine(_settings.BasePath, photoPath);

            if (File.Exists(fullPath))
            {
                File.Delete(fullPath);
                _logger.LogInformation("Photo deleted: {Path}", photoPath);

                // También intentar eliminar thumbnail
                var thumbnailPath = photoPath.Replace("photos/", "thumbnails/");
                var fullThumbnailPath = Path.Combine(_settings.BasePath, thumbnailPath);
                if (File.Exists(fullThumbnailPath))
                {
                    File.Delete(fullThumbnailPath);
                    _logger.LogInformation("Thumbnail deleted: {Path}", thumbnailPath);
                }

                return Task.FromResult(true);
            }

            return Task.FromResult(false);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting photo: {Path}", photoPath);
            return Task.FromResult(false);
        }
    }

    public Task<string> GetPhotoUrlAsync(string photoPath)
    {
        // Para local storage, retornamos la URL relativa que será servida por el endpoint
        var url = $"{_settings.BaseUrl}/{photoPath}";
        return Task.FromResult(url);
    }

    public Task<ValidationResult> ValidatePhotoAsync(string base64Image)
    {
        try
        {
            var errors = new List<string>();

            // 1. Validar que sea base64 válido
            if (string.IsNullOrEmpty(base64Image))
            {
                errors.Add("La imagen es requerida");
                return Task.FromResult(ValidationResult.Fail(errors));
            }

            byte[] imageBytes;
            try
            {
                imageBytes = Convert.FromBase64String(base64Image);
            }
            catch
            {
                errors.Add("Formato base64 inválido");
                return Task.FromResult(ValidationResult.Fail(errors));
            }

            // 2. Validar tamaño
            if (imageBytes.Length > PhotoValidationSettings.MaxSizeBytes)
            {
                errors.Add($"La imagen debe ser menor a {PhotoValidationSettings.MaxSizeBytes / (1024 * 1024)}MB");
            }

            // 3. Validar que sea una imagen válida usando ImageSharp
            try
            {
                using var image = Image.Load(imageBytes);
                if (image == null)
                {
                    errors.Add("Formato de imagen no válido");
                    return Task.FromResult(ValidationResult.Fail(errors));
                }

                // 4. Validar formato
                var format = image.Metadata.DecodedImageFormat?.Name?.ToUpper();
                if (format != null && !PhotoValidationSettings.AllowedFormats.Contains(format))
                {
                    errors.Add($"Solo se permiten formatos: {string.Join(", ", PhotoValidationSettings.AllowedFormats)}");
                }

                // 5. Validar dimensiones
                if (image.Width < PhotoValidationSettings.MinWidth || image.Height < PhotoValidationSettings.MinHeight)
                {
                    errors.Add($"La imagen debe ser al menos {PhotoValidationSettings.MinWidth}x{PhotoValidationSettings.MinHeight} pixels");
                }

                if (image.Width > PhotoValidationSettings.MaxWidth || image.Height > PhotoValidationSettings.MaxHeight)
                {
                    errors.Add($"La imagen no debe superar {PhotoValidationSettings.MaxWidth}x{PhotoValidationSettings.MaxHeight} pixels");
                }
            }
            catch
            {
                errors.Add("Formato de imagen no válido");
            }

            return Task.FromResult(errors.Any() ? ValidationResult.Fail(errors) : ValidationResult.Success());
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error validating photo");
            return Task.FromResult(ValidationResult.Fail("Error al procesar la imagen"));
        }
    }

    private void EnsureDirectoriesExist()
    {
        Directory.CreateDirectory(_photosPath);
        Directory.CreateDirectory(_thumbnailsPath);

        _logger.LogInformation("Photo storage directories ensured: {PhotosPath}, {ThumbnailsPath}",
            _photosPath, _thumbnailsPath);
    }

    private byte[] ConvertToJpeg(byte[] imageBytes)
    {
        using var image = Image.Load(imageBytes);
        using var output = new MemoryStream();

        var encoder = new JpegEncoder
        {
            Quality = _settings.JpegQuality
        };

        image.SaveAsJpeg(output, encoder);
        return output.ToArray();
    }

    private byte[] GenerateThumbnail(byte[] imageBytes)
    {
        var thumbnailSize = _settings.ThumbnailSize;

        using var image = Image.Load(imageBytes);
        using var output = new MemoryStream();

        // Calcular dimensiones manteniendo proporción
        var scale = Math.Min((float)thumbnailSize / image.Width, (float)thumbnailSize / image.Height);
        var newWidth = (int)(image.Width * scale);
        var newHeight = (int)(image.Height * scale);

        image.Mutate(x => x.Resize(newWidth, newHeight));

        var encoder = new JpegEncoder
        {
            Quality = _settings.JpegQuality
        };

        image.SaveAsJpeg(output, encoder);
        return output.ToArray();
    }

    public async Task<string?> GetFileAsBase64Async(string photoPath, CancellationToken cancellationToken = default)
    {
        try
        {
            var bytes = await GetFileAsBytesAsync(photoPath, cancellationToken);
            return bytes != null ? Convert.ToBase64String(bytes) : null;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to get file as base64: {PhotoPath}", photoPath);
            return null;
        }
    }

    public async Task<byte[]?> GetFileAsBytesAsync(string photoPath, CancellationToken cancellationToken = default)
    {
        try
        {
            var fullPath = Path.Combine(_settings.BasePath, photoPath);

            if (!File.Exists(fullPath))
            {
                _logger.LogWarning("Photo not found at path: {Path}", fullPath);
                return null;
            }

            return await File.ReadAllBytesAsync(fullPath, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to get file bytes: {PhotoPath}", photoPath);
            return null;
        }
    }
}
