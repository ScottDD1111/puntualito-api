using CleanArchitecture.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CleanArchitecture.Infrastructure.Data.Configurations;

public class TenantGeolocationSettingsConfiguration : IEntityTypeConfiguration<TenantGeolocationSettings>
{
    public void Configure(EntityTypeBuilder<TenantGeolocationSettings> builder)
    {
        builder.HasKey(t => t.SettingId);

        builder.Property(t => t.SettingId)
            .ValueGeneratedOnAdd();

        builder.Property(t => t.TenantId)
            .IsRequired();

        builder.Property(t => t.GeoAccuracyThreshold)
            .HasPrecision(5, 2);

        // Ignorar propiedad calculada (no es columna de BD)
        builder.Ignore(t => t.ValidationMode);

        // Foreign key relationships
        builder.HasOne(t => t.Tenant)
            .WithOne()
            .HasForeignKey<TenantGeolocationSettings>(t => t.TenantId)
            .OnDelete(DeleteBehavior.Cascade);

        // Default values
        builder.Property(t => t.DefaultRadiusMeters)
            .HasDefaultValue(500);

        builder.Property(t => t.StrictValidation)
            .HasDefaultValue(false);

        builder.Property(t => t.AllowCustomRadiusByGroup)
            .HasDefaultValue(true);

        builder.Property(t => t.MinAllowedRadius)
            .HasDefaultValue(TenantGeolocationSettings.SystemMinAllowedRadius);

        builder.Property(t => t.MaxAllowedRadius)
            .HasDefaultValue(TenantGeolocationSettings.SystemMaxAllowedRadius);

        builder.Property(t => t.RequireGeoValidation)
            .HasDefaultValue(true);

        builder.Property(t => t.GeoAccuracyThreshold)
            .HasDefaultValue(TenantGeolocationSettings.SystemGeoAccuracyThreshold);

        // Indices
        builder.HasIndex(t => t.TenantId)
            .IsUnique();
    }
}
