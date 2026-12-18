using CleanArchitecture.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CleanArchitecture.Infrastructure.Data.Configurations;

public class GroupConfiguration : IEntityTypeConfiguration<Group>
{
    public void Configure(EntityTypeBuilder<Group> builder)
    {
        builder.HasKey(g => g.GroupId);

        builder.Property(g => g.Name)
            .HasMaxLength(200)
            .IsRequired();

        builder.Property(g => g.IsActive)
            .HasDefaultValue(true);

        builder.Property(g => g.ModeKey)
            .HasMaxLength(50)
            .IsRequired(false);

        // ✅ RELACIÓN CON GroupTypeDefinition
        builder.HasOne(g => g.GroupTypeDefinition)
            .WithMany(gt => gt.Groups)
            .HasForeignKey(g => g.GroupTypeDefinitionId)
            .OnDelete(DeleteBehavior.Restrict)
            .IsRequired();

        // ✅ RELACIÓN CON Tenant
        builder.HasOne(g => g.Tenant)
            .WithMany()
            .HasForeignKey(g => g.TenantId)
            .OnDelete(DeleteBehavior.Restrict)
            .IsRequired();

        // ✅ RELACIÓN CON Director (Persona) - REQUERIDO
        builder.HasOne(g => g.Director)
            .WithMany()  // Persona no necesita colección de GroupsDirected
            .HasForeignKey(g => g.DirectorPersonaId)
            .OnDelete(DeleteBehavior.Restrict)
            .IsRequired(true);  // ← REQUERIDO

        // ✅ RELACIÓN CON Leader (Persona) - OPCIONAL
        builder.HasOne(g => g.Leader)
            .WithMany()
            .HasForeignKey(g => g.LeaderPersonaId)
            .OnDelete(DeleteBehavior.Restrict)
            .IsRequired(false);  // ← OPCIONAL

        builder.HasOne(g => g.Mode)
            .WithMany()  // Mode no necesita colección de Groups
            .HasForeignKey(g => g.ModeKey)
            .HasPrincipalKey(m => m.ModeKey)  // Mode usa ModeKey como PK
            .OnDelete(DeleteBehavior.Restrict)
            .IsRequired(false);  // ← OPCIONAL

        // ✅ RELACIÓN AUTO-REFERENCIAL Parent-Child
        builder.HasOne(g => g.ParentGroup)
            .WithMany(g => g.ChildGroups)
            .HasForeignKey(g => g.ParentGroupId)
            .OnDelete(DeleteBehavior.Restrict)
            .IsRequired(false);

        // ✅ Índices para performance
        builder.HasIndex(g => new { g.TenantId, g.IsActive })
            .HasDatabaseName("IX_Groups_TenantId_IsActive");

        builder.HasIndex(g => new { g.TenantId, g.GroupTypeDefinitionId })
            .HasDatabaseName("IX_Groups_TenantId_GroupTypeDefinitionId");

        builder.HasIndex(g => g.ModeKey)
            .HasDatabaseName("IX_Groups_ModeKey");
    }
}
