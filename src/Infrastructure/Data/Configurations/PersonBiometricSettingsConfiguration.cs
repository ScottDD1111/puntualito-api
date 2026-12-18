using CleanArchitecture.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CleanArchitecture.Infrastructure.Data.Configurations;

public class PersonBiometricSettingsConfiguration : IEntityTypeConfiguration<PersonBiometricSettings>
{
    public void Configure(EntityTypeBuilder<PersonBiometricSettings> builder)
    {
        builder.HasKey(pbs => pbs.SettingId);

        builder.Property(pbs => pbs.CustomFacialThreshold)
            .HasPrecision(3, 2);

        builder.Property(pbs => pbs.CustomDeviceBiometricThreshold)
            .HasPrecision(3, 2);

        builder.Property(pbs => pbs.RequireHighConfidence)
            .HasDefaultValue(false);

        builder.Property(pbs => pbs.AllowFallbackToPin)
            .HasDefaultValue(true);

        builder.Property(pbs => pbs.MaxDailyFailedAttempts)
            .HasDefaultValue(10);

        builder.Property(pbs => pbs.BiometricTemplate)
            .HasColumnType("text"); // Para datos encriptados

        // Índices
        builder.HasIndex(pbs => new { pbs.TenantId, pbs.PersonaId })
            .IsUnique();

        // Relaciones
        builder.HasOne(pbs => pbs.Tenant)
            .WithMany()
            .HasForeignKey(pbs => pbs.TenantId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(pbs => pbs.Persona)
            .WithMany()
            .HasForeignKey(pbs => pbs.PersonaId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.ToTable("PersonBiometricSettings");
    }
}
