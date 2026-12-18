using CleanArchitecture.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CleanArchitecture.Infrastructure.Data.Configurations;

public class TenantModeSettingsConfiguration : IEntityTypeConfiguration<TenantModeSettings>
{
    public void Configure(EntityTypeBuilder<TenantModeSettings> builder)
    {
        builder.HasKey(tms => tms.SettingId);

        builder.Property(tms => tms.SettingId)
            .ValueGeneratedOnAdd();

        builder.Property(tms => tms.OfflineCapabilityEnabled)
            .HasDefaultValue(true);

        builder.Property(tms => tms.SyncFrequencyMinutes)
            .HasDefaultValue(15);

        builder.Property(tms => tms.EvidenceRetentionDays)
            .HasDefaultValue(30);

        builder.Property(tms => tms.CustomConfiguration)
            .HasColumnType("text");

        builder.Property(tms => tms.AutoConfirmThreshold)
            .HasPrecision(3, 2);

        // Índices
        builder.HasIndex(tms => new { tms.TenantId, tms.ModeId })
            .IsUnique();

        // Relaciones
        builder.HasOne(tms => tms.Tenant)
            .WithMany()
            .HasForeignKey(tms => tms.TenantId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(tms => tms.Mode)
            .WithMany()
            .HasForeignKey(tms => tms.ModeId)
            .OnDelete(DeleteBehavior.Restrict);

        // Relación con TenantMode usando clave compuesta
        builder.HasOne(tms => tms.TenantMode)
            .WithMany()
            .HasForeignKey(tms => new { tms.TenantId, tms.ModeId })
            .HasPrincipalKey(tm => new { tm.TenantId, tm.ModeId })
            .OnDelete(DeleteBehavior.Restrict);

        builder.ToTable("TenantModeSettings");
    }
}
