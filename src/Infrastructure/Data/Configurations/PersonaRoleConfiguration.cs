using CleanArchitecture.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CleanArchitecture.Infrastructure.Data.Configurations;

public class PersonaRoleConfiguration : IEntityTypeConfiguration<PersonaRole>
{
    public void Configure(EntityTypeBuilder<PersonaRole> builder)
    {
        builder.HasKey(pr => pr.PersonaRoleId);

        builder.Property(pr => pr.PersonaId)
            .IsRequired();

        builder.Property(pr => pr.RoleId)
            .IsRequired();

        builder.Property(pr => pr.IsActive)
            .HasDefaultValue(true);

        builder.Property(pr => pr.Priority)
            .HasDefaultValue(100);

        builder.Property(pr => pr.AssignedAt)
            .IsRequired();

        builder.Property(pr => pr.AssignedBy)
            .HasMaxLength(100)
            .HasDefaultValue(string.Empty);

        builder.Property(pr => pr.ExpiresAt)
            .IsRequired(false);

        // === INDEXES ===

        // Unique active role per persona
        builder.HasIndex(pr => new { pr.PersonaId, pr.RoleId })
            .IsUnique()
            .HasFilter("[IsActive] = 1");

        builder.HasIndex(pr => pr.PersonaId);
        builder.HasIndex(pr => pr.RoleId);
        builder.HasIndex(pr => pr.IsActive);
        builder.HasIndex(pr => pr.ExpiresAt);

        // === RELATIONSHIPS ===

        builder.HasOne(pr => pr.Persona)
            .WithMany(p => p.PersonaRoles)
            .HasForeignKey(pr => pr.PersonaId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(pr => pr.Role)
            .WithMany(r => r.PersonaRoles)
            .HasForeignKey(pr => pr.RoleId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
