using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CleanArchitecture.Infrastructure.Data.Configurations;

public class RoleConfiguration : IEntityTypeConfiguration<Role>
{
    public void Configure(EntityTypeBuilder<Role> builder)
    {
        builder.HasKey(r => r.RoleId);

        // IDENTIFICACIÓN
        builder.Property(r => r.RoleKey)
            .HasMaxLength(20)
            .IsRequired();

        // ÍNDICE ÚNICO MODIFICADO: RoleKey único por tenant
        // Roles del sistema: RoleKey único global (TenantId = NULL)
        // Roles custom: RoleKey único por tenant
        builder.HasIndex(r => r.RoleKey)
            .IsUnique()
            .HasFilter("[TenantId] IS NULL")  // Solo para roles del sistema
            .HasDatabaseName("IX_Roles_RoleKey_System");
            
        builder.HasIndex(r => new { r.TenantId, r.RoleKey })
            .IsUnique()
            .HasFilter("[TenantId] IS NOT NULL")  // Solo para roles custom
            .HasDatabaseName("IX_Roles_TenantId_RoleKey_Custom");

        builder.Property(r => r.Name)
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(r => r.Description)
            .HasColumnType("TEXT");

        builder.Property(r => r.Capabilities)
            .HasColumnType("TEXT");

        // MULTI-TENANCY
        builder.Property(r => r.TenantId)
            .IsRequired(false);  // NULL = rol del sistema

        // JERARQUÍA Y CONTROL
        builder.Property(r => r.RoleLevel)
            .IsRequired()
            .HasDefaultValue(999);

        builder.Property(r => r.TenantScope)
            .HasConversion<string>()  // EF convertirá enum a string en DB
            .HasMaxLength(20)
            .IsRequired()
            .HasDefaultValue(TenantScope.Tenant);

        // ESTRATEGIA HÍBRIDA
        builder.Property(r => r.IsSystemRole)
            .HasDefaultValue(true);

        builder.Property(r => r.IsCustomRole)
            .HasDefaultValue(false);

        builder.Property(r => r.CreatedByRoleKey)
            .HasMaxLength(20);

        builder.Property(r => r.ExpiresAt)
            .IsRequired(false);

        // RELATIONSHIPS ACTUALIZADAS
        builder.HasOne(r => r.CreatedByPersona)
            .WithMany()
            .HasForeignKey(r => r.CreatedByPersonaId)
            .OnDelete(DeleteBehavior.SetNull);

        // ✅ NUEVA RELACIÓN PARA PersonaRole
        builder.HasMany(r => r.PersonaRoles)
            .WithOne(pr => pr.Role)
            .HasForeignKey(pr => pr.RoleId)
            .OnDelete(DeleteBehavior.Restrict);

        // ❌ ELIMINADO: Relación directa con Users
        // builder.HasMany(r => r.Users)
        //     .WithOne(u => u.Role)
        //     .HasForeignKey(u => u.RoleId)
        //     .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(r => r.PersonaRoles)
            .WithOne(ur => ur.Role)
            .HasForeignKey(ur => ur.RoleId)
            .OnDelete(DeleteBehavior.Restrict);

        // RELACIONES EXISTENTES
        builder.HasOne(r => r.Tenant)
            .WithMany()
            .HasForeignKey(r => r.TenantId)
            .OnDelete(DeleteBehavior.Cascade)  // Si borras tenant, borras roles custom
            .IsRequired(false);

        builder.HasOne(r => r.CreatedByRole)
            .WithMany()
            .HasForeignKey(r => r.CreatedByRoleKey)
            .HasPrincipalKey(r => r.RoleKey)
            .OnDelete(DeleteBehavior.Restrict)
            .IsRequired(false);

        // ÍNDICES ADICIONALES PARA PERFORMANCE
        builder.HasIndex(r => r.IsCustomRole);
        builder.HasIndex(r => r.TenantId);
        builder.HasIndex(r => r.RoleLevel);
        builder.HasIndex(r => r.ExpiresAt)
            .HasFilter("[ExpiresAt] IS NOT NULL");  // Solo indexar roles con expiración
    }
}
