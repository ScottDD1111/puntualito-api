using CleanArchitecture.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CleanArchitecture.Infrastructure.Data.Configurations;

public class RoleHierarchyConfiguration : IEntityTypeConfiguration<RoleHierarchy>
{
    public void Configure(EntityTypeBuilder<RoleHierarchy> builder)
    {
        // COMPOSITE PRIMARY KEY
        builder.HasKey(rh => new { rh.ParentRoleKey, rh.ChildRoleKey });

        // PROPERTIES
        builder.Property(rh => rh.ParentRoleKey)
            .HasMaxLength(20)
            .IsRequired();

        builder.Property(rh => rh.ChildRoleKey)
            .HasMaxLength(20)
            .IsRequired();

        // 🚨 CAMBIO CRÍTICO: RESTRICT en lugar de CASCADE
        builder.HasOne(rh => rh.ParentRole)
            .WithMany(r => r.ChildRoles)
            .HasForeignKey(rh => rh.ParentRoleKey)
            .HasPrincipalKey(r => r.RoleKey)
            .OnDelete(DeleteBehavior.Restrict);  // ⚠️ ERA CASCADE

        builder.HasOne(rh => rh.ChildRole)
            .WithMany(r => r.ParentRoles)
            .HasForeignKey(rh => rh.ChildRoleKey)
            .HasPrincipalKey(r => r.RoleKey)
            .OnDelete(DeleteBehavior.Restrict);  // ⚠️ ERA CASCADE

        // AUDITORÍA (esta puede quedarse como SetNull)
        builder.HasOne(rh => rh.CreatedByPersona)
            .WithMany()
            .HasForeignKey(rh => rh.CreatedByPersonaId)
            .OnDelete(DeleteBehavior.SetNull);

        // ÍNDICES
        builder.HasIndex(rh => rh.ParentRoleKey);
        builder.HasIndex(rh => rh.ChildRoleKey);

    }
}
