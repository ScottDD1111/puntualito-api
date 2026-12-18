namespace CleanArchitecture.Domain.Common;

public interface IAuditableEntity
{
    public bool Archived { get; set; }
    public string? LastModifiedBy { get; set; }
    public DateTimeOffset LastModified { get; set; }
    public string? CreatedBy { get; set; }
    public DateTimeOffset Created { get; set; }
}

public abstract class BaseAuditableEntity : BaseEntity, IAuditableEntity
{
    public bool Archived { get; set; }
    public DateTimeOffset Created { get; set; }
    public string? CreatedBy { get; set; }
    public DateTimeOffset LastModified { get; set; }
    public string? LastModifiedBy { get; set; }
    
}
