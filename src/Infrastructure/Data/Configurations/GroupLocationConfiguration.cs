using CleanArchitecture.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CleanArchitecture.Infrastructure.Data.Configurations;

public class GroupLocationConfiguration : IEntityTypeConfiguration<GroupLocation>
{
    public void Configure(EntityTypeBuilder<GroupLocation> builder)
    {
        builder.HasKey(gl => gl.LocationId);

        builder.Property(gl => gl.Name)
            .HasMaxLength(200)
            .IsRequired();

        builder.Property(gl => gl.Description)
            .HasMaxLength(500);

        builder.Property(gl => gl.Latitude)
            .HasPrecision(10, 7)
            .IsRequired();

        builder.Property(gl => gl.Longitude)
            .HasPrecision(10, 7)
            .IsRequired();

        builder.Property(gl => gl.RadiusMeters)
            .HasDefaultValue(100);

        builder.Property(gl => gl.IsActive)
            .HasDefaultValue(true);

        builder.Property(gl => gl.IsDefault)
            .HasDefaultValue(false);

        // Índices
        builder.HasIndex(gl => new { gl.TenantId, gl.GroupId, gl.Name });

        // Relaciones
        builder.HasOne(gl => gl.Tenant)
            .WithMany()
            .HasForeignKey(gl => gl.TenantId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(gl => gl.Group)
        .WithMany(g => g.Locations)
        .HasForeignKey(gl => gl.GroupId)
        .OnDelete(DeleteBehavior.Cascade);

        builder.ToTable("GroupLocations");
    }
}
