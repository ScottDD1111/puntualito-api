using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Common.Models;
using Microsoft.Extensions.Configuration;

namespace CleanArchitecture.Infrastructure.Services;

public class FileStorageService : IFileStorageService
{
    private readonly string _basePath;
    private readonly string _baseUrl;

    public FileStorageService(IConfiguration configuration)
    {
        _basePath = configuration["PhotoStorage:Local:BasePath"] ?? "./uploads";
        _baseUrl = configuration["PhotoStorage:Local:BaseUrl"] ?? "/api/photos";
    }

    public async Task<FileUploadResult> UploadPhotoAsync(FileUpload file, string tenantId, string personId)
    {
        try
        {
            var directory = Path.Combine(_basePath, tenantId, personId);
            Directory.CreateDirectory(directory);

            var fileName = $"profile_{DateTime.UtcNow:yyyyMMddHHmmss}.jpg";
            var filePath = Path.Combine(directory, fileName);

            using (var fileStream = new FileStream(filePath, FileMode.Create))
            {
                await file.Stream.CopyToAsync(fileStream);
            }

            var photoUrl = $"{_baseUrl}/{tenantId}/{personId}/{fileName}";

            return new FileUploadResult
            {
                IsSuccess = true,
                PhotoUrl = photoUrl,
                ThumbnailUrl = photoUrl,
                FileHash = Guid.NewGuid().ToString("N")[..16],
                FileSizeBytes = file.Length
            };
        }
        catch (Exception ex)
        {
            return new FileUploadResult
            {
                IsSuccess = false,
                ErrorMessage = ex.Message
            };
        }
    }

    public Task<bool> DeletePhotoAsync(string photoUrl)
    {
        throw new NotImplementedException();
    }

    public Task<FileInfo?> GetFileInfoAsync(string photoUrl)
    {
        throw new NotImplementedException();
    }

    public async Task<string?> GetFileAsBase64Async(string photoUrl, CancellationToken cancellationToken = default)
    {
        try
        {
            var bytes = await GetFileAsBytesAsync(photoUrl, cancellationToken);
            return bytes != null ? Convert.ToBase64String(bytes) : null;
        }
        catch (Exception)
        {
            // Log error pero no interrumpir
            return null;
        }
    }

    public async Task<byte[]?> GetFileAsBytesAsync(string photoUrl, CancellationToken cancellationToken = default)
    {
        try
        {
            Console.WriteLine($"\n=== Processing PhotoUrl: {photoUrl} ===");
            var personId = ExtractPersonIdFromUrl(photoUrl);
            var localPath = ConvertUrlToLocalPath(photoUrl);

            Console.WriteLine($"PersonId extracted: {personId}");
            Console.WriteLine($"LocalPath found: {localPath}");
            Console.WriteLine($"FileExists: {File.Exists(localPath ?? "")}");

            if (string.IsNullOrEmpty(localPath) || !File.Exists(localPath))
            {
                return null;
            }

            return await File.ReadAllBytesAsync(localPath, cancellationToken);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Error: {ex.Message}");
            return null;
        }
    }
    /// <summary>
    /// Convierte URL pública a path local del archivo
    /// </summary>
    private string? ConvertUrlToLocalPath(string photoUrl)
    {
        try
        {
            if (string.IsNullOrEmpty(photoUrl))
                return null;

            // Extraer personId de la URL
            var personId = ExtractPersonIdFromUrl(photoUrl);
            if (string.IsNullOrEmpty(personId))
                return null;

            // Determinar si es thumbnail
            var isThumbnail = photoUrl.StartsWith("thumbnails/");

            return FindActualPhotoPath(personId, isThumbnail);
        }
        catch
        {
            return null;
        }
    }

    private string? ExtractPersonIdFromUrl(string photoUrl)
    {
        try
        {
            Console.WriteLine($"Extracting PersonId from: {photoUrl}");

            // URL pattern: "photos/tenant-id/person-id.jpg" o "thumbnails/tenant-id/person-id.jpg"
            var parts = photoUrl.Split('/');
            Console.WriteLine($"URL parts: [{string.Join(", ", parts)}]");

            if (parts.Length >= 3)
            {
                var fileName = parts[parts.Length - 1]; // "person-id.jpg"
                Console.WriteLine($"FileName: {fileName}");

                var personId = Path.GetFileNameWithoutExtension(fileName); // "person-id"
                Console.WriteLine($"PersonId extracted: {personId}");

                // Validar que sea un GUID válido
                if (Guid.TryParse(personId, out _))
                {
                    Console.WriteLine($"Valid GUID: {personId}");
                    return personId;
                }
                else
                {
                    Console.WriteLine($"Invalid GUID: {personId}");
                }
            }
            else
            {
                Console.WriteLine($"Not enough parts in URL");
            }

            return null;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Error extracting PersonId: {ex.Message}");
            return null;
        }
    }
    private string? FindActualPhotoPath(string personId, bool isThumbnail = false)
    {
        try
        {
            Console.WriteLine($"\n=== FindActualPhotoPath ===");
            Console.WriteLine($"Looking for PersonId: {personId}");
            Console.WriteLine($"IsThumbnail: {isThumbnail}");

            var baseDir = new DirectoryInfo(_basePath);
            if (!baseDir.Exists)
            {
                Console.WriteLine($"Base directory doesn't exist: {_basePath}");
                return null;
            }

            // Buscar archivos que contengan el personId en el path
            var allFiles = baseDir.GetFiles("*.jpg", SearchOption.AllDirectories);
            Console.WriteLine($"Total JPG files found: {allFiles.Length}");

            foreach (var file in allFiles)
            {
                Console.WriteLine($"Checking file: {file.FullName}");
                Console.WriteLine($"  - Directory contains PersonId: {file.DirectoryName?.Contains(personId)}");
                Console.WriteLine($"  - FileName contains PersonId: {file.Name.Contains(personId)}");

                // Verificar si el path contiene el personId
                if (file.DirectoryName != null && file.DirectoryName.Contains(personId))
                {
                    Console.WriteLine($"  - MATCH by directory! File: {file.FullName}");

                    // Para thumbnails, buscar archivos con "thumb" en el nombre o en subdirectorio thumbnails
                    if (isThumbnail)
                    {
                        if (file.Name.Contains("thumb") || file.DirectoryName.Contains("thumbnail"))
                        {
                            Console.WriteLine($"  - THUMBNAIL MATCH! Returning: {file.FullName}");
                            return file.FullName;
                        }
                    }
                    else
                    {
                        // Para fotos principales, evitar thumbnails
                        if (!file.Name.Contains("thumb") && !file.DirectoryName.Contains("thumbnail"))
                        {
                            Console.WriteLine($"  - PROFILE PHOTO MATCH! Returning: {file.FullName}");
                            return file.FullName;
                        }
                    }
                }
            }

            Console.WriteLine($"No matching file found for PersonId: {personId}");
            return null;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Error in FindActualPhotoPath: {ex.Message}");
            return null;
        }
    }

}
