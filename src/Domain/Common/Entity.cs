namespace CleanArchitecture.Domain.Common;

public interface IEntity
{
    object Id { get; set; }
}

public abstract class Entity<TId> : BaseAuditableEntity, IEntity
{
    public virtual TId Id { get; set; } = default!;
    object IEntity.Id { get => (TId)Id!; set => Id = (TId)value; }
}

public abstract class Entity : Entity<Guid>
{
    public override Guid Id { get; set; } = Guid.NewGuid();
}
