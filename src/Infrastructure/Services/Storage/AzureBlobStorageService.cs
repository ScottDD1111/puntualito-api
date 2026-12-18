using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Common.Models;
using CleanArchitecture.Application.Common.Settings;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.Processing;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;

namespace CleanArchitecture.Infrastructure.Services.Storage;

/// <summary>
/// Implementación de almacenamiento en Azure Blob Storage
/// </summary>
public class AzureBlobStorageService : IPhotoStorageService
{
    private readonly AzureBlobSettings _settings;
    private readonly ILogger<AzureBlobStorageService> _logger;
    private readonly BlobServiceClient _blobServiceClient;

    public AzureBlobStorageService(
        IOptions<PhotoStorageSettings> options,
        ILogger<AzureBlobStorageService> logger)
    {
        _settings = options.Value.Azure;
        _logger = logger;

        if (string.IsNullOrEmpty(_settings.ConnectionString))
        {
            throw new InvalidOperationException("Azure Blob Storage connection string is required");
        }

        _blobServiceClient = new BlobServiceClient(_settings.ConnectionString);

        _logger.LogInformation("Azure Blob Storage Service initialized with container: {ContainerName}",
            _settings.ContainerName);
    }

    public async Task<PhotoUploadResult> SavePhotoAsync(string base64Image, string personId, Guid tenantId)
    {
        try
        {
            _logger.LogInformation("Saving photo to Azure Blob for person {PersonId} in tenant {TenantId}",
                personId, tenantId);

            // 1. Validar la imagen
            var validationResult = await ValidatePhotoAsync(base64Image);
            if (!validationResult.IsValid)
            {
                throw new InvalidOperationException($"Invalid photo: {validationResult.ErrorMessage}");
            }

            // 2. Procesar imagen
            var imageBytes = Convert.FromBase64String(base64Image);

            // Validar imagen usando ImageSharp
            using var testImage = Image.Load(imageBytes);
            if (testImage == null)
            {
                throw new InvalidOperationException("Could not decode image");
            }

            var jpegBytes = ConvertToJpeg(imageBytes);
            var thumbnailBytes = GenerateThumbnail(imageBytes);

            // 3. Generar blob names
            var blobName = $"{tenantId}/{personId}.jpg";
            var thumbnailBlobName = $"{tenantId}/{personId}_thumb.jpg";

            // 4. Upload imagen principal
            var blobContainerClient = _blobServiceClient.GetBlobContainerClient(_settings.ContainerName);
            await blobContainerClient.CreateIfNotExistsAsync(PublicAccessType.BlobContainer);

            var blobClient = blobContainerClient.GetBlobClient(blobName);
            using var photoStream = new MemoryStream(jpegBytes);

            var uploadOptions = new BlobUploadOptions
            {
                HttpHeaders = new BlobHttpHeaders
                {
                    ContentType = "image/jpeg",
                    CacheControl = "public, max-age=31536000" // 1 año
                }
            };

            await blobClient.UploadAsync(photoStream, uploadOptions);

            // 5. Upload thumbnail
            string thumbnailUrl = "";
            if (_settings.GenerateThumbnails)
            {
                var thumbnailContainerClient = _blobServiceClient.GetBlobContainerClient(_settings.ThumbnailContainerName);
                await thumbnailContainerClient.CreateIfNotExistsAsync(PublicAccessType.BlobContainer);

                var thumbnailBlobClient = thumbnailContainerClient.GetBlobClient(thumbnailBlobName);
                using var thumbnailStream = new MemoryStream(thumbnailBytes);
                await thumbnailBlobClient.UploadAsync(thumbnailStream, uploadOptions);

                thumbnailUrl = thumbnailBlobClient.Uri.ToString();
            }

            // 6. Generar URLs
            var photoUrl = blobClient.Uri.ToString();
            if (string.IsNullOrEmpty(thumbnailUrl))
            {
                thumbnailUrl = photoUrl;
            }

            // Si hay CDN configurado, usar esas URLs
            if (!string.IsNullOrEmpty(_settings.CdnBaseUrl))
            {
                photoUrl = $"{_settings.CdnBaseUrl}/{_settings.ContainerName}/{blobName}";
                thumbnailUrl = _settings.GenerateThumbnails
                    ? $"{_settings.CdnBaseUrl}/{_settings.ThumbnailContainerName}/{thumbnailBlobName}"
                    : photoUrl;
            }

            _logger.LogInformation("Photo saved to Azure Blob. Size: {Size} bytes, Dimensions: {Width}x{Height}. URLs: {PhotoUrl}, {ThumbnailUrl}",
                jpegBytes.Length, testImage.Width, testImage.Height, photoUrl, thumbnailUrl);

            return PhotoUploadResult.Success(
                photoUrl,
                thumbnailUrl,
                jpegBytes.Length,
                "JPEG",
                testImage.Width,
                testImage.Height);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error saving photo to Azure for person {PersonId}", personId);
            throw;
        }
    }

    public async Task<Stream> GetPhotoAsync(string photoPath)
    {
        try
        {
            var blobClient = _blobServiceClient.GetBlobContainerClient(_settings.ContainerName)
                .GetBlobClient(photoPath);

            if (!await blobClient.ExistsAsync())
            {
                throw new FileNotFoundException($"Photo not found: {photoPath}");
            }

            var response = await blobClient.DownloadStreamingAsync();
            return response.Value.Content;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting photo from Azure: {PhotoPath}", photoPath);
            throw;
        }
    }

    public async Task<bool> DeletePhotoAsync(string photoPath)
    {
        try
        {
            var blobClient = _blobServiceClient.GetBlobContainerClient(_settings.ContainerName)
                .GetBlobClient(photoPath);

            var response = await blobClient.DeleteIfExistsAsync();

            if (response.Value)
            {
                _logger.LogInformation("Photo deleted from Azure: {PhotoPath}", photoPath);

                // También intentar eliminar thumbnail
                var thumbnailPath = photoPath.Replace($"{_settings.ContainerName}/", "").Replace(".jpg", "_thumb.jpg");
                var thumbnailClient = _blobServiceClient.GetBlobContainerClient(_settings.ThumbnailContainerName)
                    .GetBlobClient(thumbnailPath);
                await thumbnailClient.DeleteIfExistsAsync();
            }

            return response.Value;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting photo from Azure: {PhotoPath}", photoPath);
            return false;
        }
    }

    public Task<string> GetPhotoUrlAsync(string photoPath)
    {
        // En Azure, las URLs son directas (no pasan por nuestro endpoint)
        if (!string.IsNullOrEmpty(_settings.CdnBaseUrl))
        {
            return Task.FromResult($"{_settings.CdnBaseUrl}/{photoPath}");
        }

        return Task.FromResult($"https://{GetStorageAccountName()}.blob.core.windows.net/{_settings.ContainerName}/{photoPath}");
    }

    public Task<ValidationResult> ValidatePhotoAsync(string base64Image)
    {
        try
        {
            var errors = new List<string>();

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

            if (imageBytes.Length > PhotoValidationSettings.MaxSizeBytes)
            {
                errors.Add($"La imagen debe ser menor a {PhotoValidationSettings.MaxSizeBytes / (1024 * 1024)}MB");
            }

            // Validar usando ImageSharp
            try
            {
                using var image = Image.Load(imageBytes);

                // Validar dimensiones
                if (image.Width < PhotoValidationSettings.MinWidth || image.Height < PhotoValidationSettings.MinHeight)
                {
                    errors.Add($"La imagen debe ser al menos {PhotoValidationSettings.MinWidth}x{PhotoValidationSettings.MinHeight} pixels");
                }

                if (image.Width > PhotoValidationSettings.MaxWidth || image.Height > PhotoValidationSettings.MaxHeight)
                {
                    errors.Add($"La imagen no debe superar {PhotoValidationSettings.MaxWidth}x{PhotoValidationSettings.MaxHeight} pixels");
                }

                // Validar formato
                var format = image.Metadata.DecodedImageFormat?.Name?.ToUpper();
                if (format != null && !PhotoValidationSettings.AllowedFormats.Contains(format))
                {
                    errors.Add($"Solo se permiten formatos: {string.Join(", ", PhotoValidationSettings.AllowedFormats)}");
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
            _logger.LogError(ex, "Error validating photo for Azure");
            return Task.FromResult(ValidationResult.Fail("Error al procesar la imagen"));
        }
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
            _logger.LogWarning(ex, "Failed to get file as base64 from Azure: {PhotoPath}", photoPath);
            return null;
        }
    }

    public async Task<byte[]?> GetFileAsBytesAsync(string photoPath, CancellationToken cancellationToken = default)
    {
        try
        {
            // Extraer el blob name si es una URL completa
            var blobName = ExtractBlobNameFromUrl(photoPath);

            // Detectar el container basado en la URL
            var containerName = photoPath.Contains("/thumbnails/")
                ? _settings.ThumbnailContainerName
                : _settings.ContainerName;

            var blobClient = _blobServiceClient.GetBlobContainerClient(containerName)
                .GetBlobClient(blobName);

            if (!await blobClient.ExistsAsync(cancellationToken))
            {
                _logger.LogWarning("Blob not found: {BlobName} in container {Container}", blobName, containerName);
                return null;
            }

            var response = await blobClient.DownloadContentAsync(cancellationToken);
            return response.Value.Content.ToArray();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to get file bytes from Azure: {PhotoPath}", photoPath);
            return null;
        }
    }

    /// <summary>
    /// Extrae el nombre del blob desde una URL completa de Azure Blob Storage
    /// </summary>
    private string ExtractBlobNameFromUrl(string photoPathOrUrl)
    {
        if (string.IsNullOrEmpty(photoPathOrUrl))
            return photoPathOrUrl;

        // Si es una URL completa de Azure Blob, extraer solo el path del blob
        // URL formato: https://account.blob.core.windows.net/container/tenant/person.jpg
        if (photoPathOrUrl.StartsWith("http://") || photoPathOrUrl.StartsWith("https://"))
        {
            try
            {
                var uri = new Uri(photoPathOrUrl);
                var segments = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);

                // El primer segmento es el container, el resto es el blob name
                if (segments.Length >= 2)
                {
                    // Unir desde el segundo segmento (después del container)
                    return string.Join("/", segments.Skip(1));
                }
            }
            catch
            {
                // Si falla el parsing, devolver el original
            }
        }

        return photoPathOrUrl;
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

    private string GetStorageAccountName()
    {
        // Extraer nombre de storage account del connection string
        try
        {
            var parts = _settings.ConnectionString.Split(';');
            var accountNamePart = parts.FirstOrDefault(p => p.StartsWith("AccountName="));
            return accountNamePart?.Split('=')[1] ?? "puntualito";
        }
        catch
        {
            return "puntualito";
        }
    }
}
