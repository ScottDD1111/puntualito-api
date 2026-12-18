using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CleanArchitecture.Infrastructure.Data.Configurations;

public class AuditLogConfiguration : IEntityTypeConfiguration<AuditLog>
{
    public void Configure(EntityTypeBuilder<AuditLog> builder)
    {
        builder.HasKey(al => al.LogId);

        builder.Property(al => al.LogLevel)
            .HasConversion<string>() // Guarda como string: "Info", "Error", etc.
            .HasMaxLength(20)
            .IsRequired();

        builder.Property(al => al.EventType)
            .HasConversion<string>()
            .HasMaxLength(20)
            .IsRequired();

        builder.Property(al => al.Success)
            .IsRequired()
            .HasDefaultValue(true);

        builder.Property(al => al.DurationMs)
            .HasColumnName("DurationMs");

        // Campos originales
        builder.Property(al => al.Action)
            .HasMaxLength(100) // Aumentado de 50 a 100
            .IsRequired();

        builder.Property(al => al.EntityType)
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(al => al.OldValues)
            .HasColumnType("nvarchar(max)");

        builder.Property(al => al.NewValues)
            .HasColumnType("nvarchar(max)");

        builder.Property(al => al.IpAddress)
            .HasMaxLength(45)
            .IsRequired();

        builder.Property(al => al.UserAgent)
            .HasMaxLength(500);

        builder.Property(al => al.Timestamp)
            .HasDefaultValueSql("GETUTCDATE()");

        builder.Property(al => al.AdditionalData)
            .HasColumnType("nvarchar(max)");

        // ⭐ ÍNDICES ACTUALIZADOS (agregamos los nuevos campos)
        builder.HasIndex(al => new { al.TenantId, al.Timestamp });
        builder.HasIndex(al => new { al.EntityType, al.EntityId });
        builder.HasIndex(al => new { al.PersonaId, al.Timestamp });
        builder.HasIndex(al => new { al.TenantId, al.Action });

        builder.HasIndex(al => new { al.TenantId, al.LogLevel, al.Timestamp })
            .HasDatabaseName("IX_AuditLogs_Tenant_Level_Time");

        builder.HasIndex(al => new { al.EventType, al.Timestamp })
            .HasDatabaseName("IX_AuditLogs_EventType_Time");

        builder.HasIndex(al => new { al.Success, al.LogLevel })
            .HasDatabaseName("IX_AuditLogs_Success_Level")
            .HasFilter("[Success] = 0"); // Solo indexar fallos

        // Relaciones
        builder.HasOne(al => al.Tenant)
            .WithMany()
            .HasForeignKey(al => al.TenantId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(al => al.Persona)
            .WithMany()
            .HasForeignKey(al => al.PersonaId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.ToTable("AuditLogs");
    }
}
