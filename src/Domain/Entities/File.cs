// ===============================================================================
// 9. File.cs - Archivos del sistema (evidencias, fotos, documentos)
// ===============================================================================
using CleanArchitecture.Domain.Common;

namespace CleanArchitecture.Domain.Entities;

public class File : BaseAuditableEntity
{
    public Guid FileId { get; set; }
    public Guid TenantId { get; set; }
    public required string OriginalFileName { get; set; }
    public required string StoredFileName { get; set; }
    public required string FilePath { get; set; } // Path en el storage
    public required string ContentType { get; set; }
    public long FileSizeBytes { get; set; }
    public required string FileCategory { get; set; } // "EVIDENCE", "AVATAR", "DOCUMENT", etc.
    public string? Description { get; set; }
    public Guid? RelatedEntityId { get; set; } // ID de la entidad relacionada
    public string? RelatedEntityType { get; set; } // Tipo de entidad relacionada
    public bool IsPublic { get; set; } = false;
    public DateTime? ExpiresAt { get; set; }

    // Navigation properties
    public virtual Tenant Tenant { get; set; } = null!;
}
