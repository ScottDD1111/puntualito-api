using CleanArchitecture.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CleanArchitecture.Infrastructure.Data.Configurations;

public class TenantModeConfiguration : IEntityTypeConfiguration<TenantMode>
{
    public void Configure(EntityTypeBuilder<TenantMode> builder)
    {
        builder.HasKey(tm => tm.Id);

        builder.Property(tm => tm.Id)
            .ValueGeneratedOnAdd();

        builder.Property(tm => tm.IsEnabled)
            .HasDefaultValue(true);

        builder.Property(tm => tm.Priority)
            .HasDefaultValue(1);

        // Índices
        builder.HasIndex(tm => new { tm.TenantId, tm.ModeId })
            .IsUnique();

        // Relaciones
        builder.HasOne(tm => tm.Tenant)
            .WithMany(t => t.TenantModes)  // 👈 Corregido
            .HasForeignKey(tm => tm.TenantId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(tm => tm.Mode)
            .WithMany()
            .HasForeignKey(tm => tm.ModeId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.ToTable("TenantModes");
    }
}
