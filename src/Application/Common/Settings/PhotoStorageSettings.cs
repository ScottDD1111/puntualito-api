// src/Application/Common/Settings/PhotoStorageSettings.cs
namespace CleanArchitecture.Application.Common.Settings;

/// <summary>
/// Configuración principal para almacenamiento de fotos
/// </summary>
public class PhotoStorageSettings
{
    public const string Section = "PhotoStorage";

    /// <summary>
    /// Modo de almacenamiento: "Local" o "Azure"
    /// </summary>
    public string Mode { get; set; } = "Local";

    /// <summary>
    /// Configuración para almacenamiento local
    /// </summary>
    public LocalStorageSettings Local { get; set; } = new();

    /// <summary>
    /// Configuración para Azure Blob Storage
    /// </summary>
    public AzureBlobSettings Azure { get; set; } = new();
}

/// <summary>
/// Configuración para almacenamiento local en file system
/// </summary>
public class LocalStorageSettings
{
    /// <summary>
    /// Ruta base donde se guardan las fotos (ej: "./uploads" o "/app/uploads")
    /// </summary>
    public string BasePath { get; set; } = "./uploads";

    /// <summary>
    /// Tamaño máximo en MB
    /// </summary>
    public int MaxSizeMB { get; set; } = 5;

    /// <summary>
    /// Tamaño del thumbnail en pixels
    /// </summary>
    public int ThumbnailSize { get; set; } = 150;

    /// <summary>
    /// Calidad de compresión JPEG (0-100)
    /// </summary>
    public int JpegQuality { get; set; } = 85;

    /// <summary>
    /// URL base para servir las fotos (ej: "https://api.midominio.com/api/photos" o "/api/photos")
    /// </summary>
    public string BaseUrl { get; set; } = "/api/photos";
}

/// <summary>
/// Configuración para Azure Blob Storage
/// </summary>
public class AzureBlobSettings
{
    /// <summary>
    /// Connection string de Azure Storage
    /// </summary>
    public string ConnectionString { get; set; } = string.Empty;

    /// <summary>
    /// Nombre del container para fotos
    /// </summary>
    public string ContainerName { get; set; } = "photos";

    /// <summary>
    /// Nombre del container para thumbnails
    /// </summary>
    public string ThumbnailContainerName { get; set; } = "thumbnails";

    /// <summary>
    /// Tamaño máximo en MB
    /// </summary>
    public int MaxSizeMB { get; set; } = 5;

    /// <summary>
    /// Generar thumbnails automáticamente
    /// </summary>
    public bool GenerateThumbnails { get; set; } = true;

    /// <summary>
    /// Tamaño del thumbnail en pixels
    /// </summary>
    public int ThumbnailSize { get; set; } = 150;

    /// <summary>
    /// Calidad de compresión JPEG (0-100)
    /// </summary>
    public int JpegQuality { get; set; } = 85;

    /// <summary>
    /// CDN URL base si se usa (opcional)
    /// </summary>
    public string? CdnBaseUrl { get; set; }
}
