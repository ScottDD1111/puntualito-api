using CleanArchitecture.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CleanArchitecture.Infrastructure.Data.Configurations;

public class ModeConfiguration : IEntityTypeConfiguration<Mode>
{
    public void Configure(EntityTypeBuilder<Mode> builder)
    {
        builder.HasKey(m => m.ModeId);

        builder.Property(m => m.ModeId)
            .ValueGeneratedOnAdd();

        builder.Property(m => m.ModeKey)
            .HasMaxLength(50)
            .IsRequired();

        builder.Property(m => m.Name)
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(m => m.Description)
            .HasMaxLength(500);

        builder.Property(m => m.RequiredCapabilities)
            .HasColumnType("text")
            .IsRequired();

        builder.Property(m => m.IsSystemMode)
            .HasDefaultValue(false);

        builder.Property(m => m.IsActive)
            .HasDefaultValue(true);

        // Índices
        builder.HasIndex(m => m.ModeKey)
            .IsUnique();

        builder.ToTable("Modes");
    }
}
