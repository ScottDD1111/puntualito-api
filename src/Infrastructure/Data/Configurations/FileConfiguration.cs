using CleanArchitecture.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using DomainFile = CleanArchitecture.Domain.Entities.File;

namespace CleanArchitecture.Infrastructure.Data.Configurations;

public class FileConfiguration : IEntityTypeConfiguration<DomainFile>
{
    public void Configure(EntityTypeBuilder<DomainFile> builder)
    {
        builder.HasKey(f => f.FileId);

        builder.Property(f => f.OriginalFileName)
            .HasMaxLength(255)
            .IsRequired();

        builder.Property(f => f.StoredFileName)
            .HasMaxLength(255)
            .IsRequired();

        builder.Property(f => f.FilePath)
            .HasMaxLength(1000)
            .IsRequired();

        builder.Property(f => f.ContentType)
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(f => f.FileCategory)
            .HasMaxLength(50)
            .IsRequired();

        builder.Property(f => f.Description)
            .HasMaxLength(500);

        builder.Property(f => f.RelatedEntityType)
            .HasMaxLength(100);

        builder.Property(f => f.IsPublic)
            .HasDefaultValue(false);

        // Índices
        builder.HasIndex(f => f.StoredFileName)
            .IsUnique();

        builder.HasIndex(f => new { f.TenantId, f.FileCategory });
        builder.HasIndex(f => new { f.RelatedEntityId, f.RelatedEntityType });

        // Relaciones
        builder.HasOne(f => f.Tenant)
            .WithMany()
            .HasForeignKey(f => f.TenantId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.ToTable("Files");
    }
}
