using CleanArchitecture.Application.Common.Models;

namespace CleanArchitecture.Application.Common.Interfaces;

/// <summary>
/// Servicio para almacenamiento de fotos con soporte para múltiples backends (Local, Azure, etc.)
/// </summary>
public interface IPhotoStorageService
{
    /// <summary>
    /// Guarda una foto desde base64 y genera thumbnail automáticamente
    /// </summary>
    /// <param name="base64Image">Imagen en formato base64</param>
    /// <param name="personId">ID de la persona</param>
    /// <param name="tenantId">ID del tenant para organización</param>
    /// <returns>Resultado con URLs de foto y thumbnail</returns>
    Task<PhotoUploadResult> SavePhotoAsync(string base64Image, string personId, Guid tenantId);

    /// <summary>
    /// Obtiene el stream de una foto por su path
    /// </summary>
    /// <param name="photoPath">Path relativo de la foto</param>
    /// <returns>Stream de la imagen</returns>
    Task<Stream> GetPhotoAsync(string photoPath);

    /// <summary>
    /// Elimina una foto y su thumbnail
    /// </summary>
    /// <param name="photoPath">Path relativo de la foto</param>
    /// <returns>True si se eliminó correctamente</returns>
    Task<bool> DeletePhotoAsync(string photoPath);

    /// <summary>
    /// Obtiene la URL pública de una foto
    /// </summary>
    /// <param name="photoPath">Path relativo de la foto</param>
    /// <returns>URL completa accesible</returns>
    Task<string> GetPhotoUrlAsync(string photoPath);

    /// <summary>
    /// Valida que una imagen en base64 cumpla con los requisitos
    /// </summary>
    /// <param name="base64Image">Imagen en base64</param>
    /// <returns>Resultado de validación</returns>
    Task<ValidationResult> ValidatePhotoAsync(string base64Image);

    Task<string?> GetFileAsBase64Async(string photoPath, CancellationToken cancellationToken = default);
    Task<byte[]?> GetFileAsBytesAsync(string photoPath, CancellationToken cancellationToken = default);
}
