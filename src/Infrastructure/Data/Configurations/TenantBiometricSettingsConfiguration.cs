using CleanArchitecture.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CleanArchitecture.Infrastructure.Data.Configurations;

public class TenantBiometricSettingsConfiguration : IEntityTypeConfiguration<TenantBiometricSettings>
{
    public void Configure(EntityTypeBuilder<TenantBiometricSettings> builder)
    {
        builder.HasKey(t => t.SettingId);

        builder.Property(t => t.SettingId)
            .ValueGeneratedOnAdd();

        builder.Property(t => t.TenantId)
            .IsRequired();

        // Decimal precision for thresholds
        builder.Property(t => t.FacialRecognitionThreshold)
            .HasPrecision(3, 2);

        builder.Property(t => t.DeviceBiometricThreshold)
            .HasPrecision(3, 2);

        builder.Property(t => t.MinAllowedThreshold)
            .HasPrecision(3, 2);

        builder.Property(t => t.MaxAllowedThreshold)
            .HasPrecision(3, 2);

        // Foreign key relationships
        builder.HasOne(t => t.Tenant)
            .WithOne()
            .HasForeignKey<TenantBiometricSettings>(t => t.TenantId)
            .OnDelete(DeleteBehavior.Cascade);

        // Default values
        builder.Property(t => t.FacialRecognitionThreshold)
            .HasDefaultValue(0.75m);

        builder.Property(t => t.DeviceBiometricThreshold)
            .HasDefaultValue(0.80m);

        builder.Property(t => t.PinFallbackEnabled)
            .HasDefaultValue(true);

        builder.Property(t => t.RequirePhotoEvidence)
            .HasDefaultValue(false);

        builder.Property(t => t.AllowCustomThresholdsByPerson)
            .HasDefaultValue(false);

        builder.Property(t => t.MinAllowedThreshold)
            .HasDefaultValue(0.50m);

        builder.Property(t => t.MaxAllowedThreshold)
            .HasDefaultValue(0.95m);

        builder.Property(t => t.BiometricRetryLimit)
            .HasDefaultValue(3);

        // Indices
        builder.HasIndex(t => t.TenantId)
            .IsUnique();
    }
}
