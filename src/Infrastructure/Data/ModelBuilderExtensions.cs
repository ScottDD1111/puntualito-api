using System.Linq.Expressions;
using CleanArchitecture.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Infrastructure.Data;

public static class ModelBuilderExtensions
{
    public static void ApplyArchivedFilter(this ModelBuilder modelBuilder)
    {
        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            var entityClrType = entityType.ClrType;

            if (!typeof(IAuditableEntity).IsAssignableFrom(entityClrType))
                continue;

            var entityParameter = Expression.Parameter(entityClrType, "entity");

            var archivedPropertyAccess = Expression.Call(
                typeof(EF).GetMethod(nameof(EF.Property))!.MakeGenericMethod(typeof(bool)),
                entityParameter,
                Expression.Constant(nameof(IAuditableEntity.Archived))
            );

            var notArchivedExpression = Expression.Equal(archivedPropertyAccess, Expression.Constant(false));
            var archivedFilterLambda = Expression.Lambda(notArchivedExpression, entityParameter);

            modelBuilder.Entity(entityClrType).HasQueryFilter(archivedFilterLambda);
        }
    }
}
