using CleanArchitecture.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CleanArchitecture.Infrastructure.Data.Configurations;

public class GroupTypeDefinitionConfiguration : IEntityTypeConfiguration<GroupTypeDefinition>
{
    public void Configure(EntityTypeBuilder<GroupTypeDefinition> builder)
    {
        builder.HasKey(gt => gt.GroupTypeDefinitionId);

        builder.Property(gt => gt.TypeKey)
            .HasMaxLength(50)
            .IsRequired();

        builder.Property(gt => gt.DisplayName)
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(gt => gt.Description)
            .HasMaxLength(500);

        builder.Property(gt => gt.Color)
            .HasMaxLength(20)
            .HasDefaultValue("#3B82F6");

        builder.Property(gt => gt.Icon)
            .HasMaxLength(50)
            .HasDefaultValue("users");

        builder.Property(gt => gt.IsSystemDefault)
            .HasDefaultValue(false);

        builder.Property(gt => gt.IsActive)
            .HasDefaultValue(true);

        // Relación con Tenant
        builder.HasOne<Tenant>()
            .WithMany()
            .HasForeignKey(gt => gt.TenantId)
            .OnDelete(DeleteBehavior.Restrict);

        // Índices para performance
        builder.HasIndex(gt => new { gt.TenantId, gt.TypeKey })
            .IsUnique()
            .HasDatabaseName("IX_GroupTypeDefinitions_TenantId_TypeKey");

        builder.HasIndex(gt => new { gt.TenantId, gt.IsActive });
    }
}
