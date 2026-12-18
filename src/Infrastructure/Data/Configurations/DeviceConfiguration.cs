using CleanArchitecture.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CleanArchitecture.Infrastructure.Data.Configurations;

public class DeviceConfiguration : IEntityTypeConfiguration<Device>
{
    public void Configure(EntityTypeBuilder<Device> builder)
    {
        builder.HasKey(d => d.DeviceId);

        // 🔄 CAMBIAR: DeviceKey → PhysicalDeviceId
        builder.Property(d => d.PhysicalDeviceId)
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(d => d.Name)
            .HasMaxLength(200)
            .IsRequired();

        builder.Property(d => d.Description)
            .HasMaxLength(500);

        builder.Property(d => d.DeviceType)
            .HasMaxLength(50)
            .IsRequired();

        builder.Property(d => d.IsActive)
            .HasDefaultValue(true);

        builder.Property(d => d.RequiresBiometric)
            .HasDefaultValue(false);

        builder.Property(d => d.SupportsOffline)
            .HasDefaultValue(true);

        builder.Property(d => d.CurrentVersion)
            .HasMaxLength(50);

        builder.Property(d => d.IpAddress)
            .HasMaxLength(45);

        // 🆕 NUEVAS PROPIEDADES:
        builder.Property(d => d.Platform)
            .HasMaxLength(20);

        builder.Property(d => d.Model)
            .HasMaxLength(200);

        builder.Property(d => d.IsApproved)
            .HasDefaultValue(true);

        // 🆕 CLAVE ALTERNATIVA PARA RELACIÓN:
        builder.HasAlternateKey(d => d.PhysicalDeviceId);

        // Misma precision que Tenant y GroupLocation: 7 decimales son ~1 cm.
        // Sin esto EF usa decimal(18,2) y una latitud se guarda con DOS decimales
        // (-34.6037 -> -34.60, unos 400 metros). Un terminal fijo mal ubicado hace que el
        // geocerco mida contra el lugar equivocado, sin que nada falle a la vista.
        builder.Property(d => d.GeoLat)
            .HasPrecision(10, 7);

        builder.Property(d => d.GeoLng)
            .HasPrecision(10, 7);

        // Índices
        builder.HasIndex(d => d.PhysicalDeviceId)
            .IsUnique();

        builder.HasIndex(d => new { d.TenantId, d.Name });

        // Index for assigned persona
        builder.HasIndex(d => d.AssignedPersonaId)
            .IsUnique()
            .HasFilter("[AssignedPersonaId] IS NOT NULL");

        // Relaciones
        builder.HasOne(d => d.Tenant)
            .WithMany(t => t.Devices)
            .HasForeignKey(d => d.TenantId)
            .OnDelete(DeleteBehavior.Restrict);

        // Relación con Persona
        builder.HasOne(d => d.AssignedPersona)
            .WithOne(p => p.AssignedDevice)
            .HasForeignKey<Device>(d => d.AssignedPersonaId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.ToTable("Devices");
    }
}
