using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CleanArchitecture.Infrastructure.Data.Configurations;

public class AttendanceConfiguration : IEntityTypeConfiguration<Attendance>
{
    public void Configure(EntityTypeBuilder<Attendance> builder)
    {
        builder.HasKey(a => a.AttendanceId);

        // 🔄 CAMBIAR: DeviceId → PhysicalDeviceId
        builder.Property(a => a.PhysicalDeviceId)
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(a => a.GeoLat)
            .HasPrecision(10, 7);

        builder.Property(a => a.GeoLng)
            .HasPrecision(10, 7);

        builder.Property(a => a.GeoAccuracy)
            .HasPrecision(5, 2);

        builder.Property(a => a.GeoDistanceMeters)
            .HasPrecision(8, 2);

        builder.Property(a => a.BiometricConfidence)
            .HasPrecision(3, 2);

        builder.Property(a => a.BiometricThresholdUsed)
            .HasPrecision(3, 2);

        // Foreign Key Relationships
        builder.HasOne(a => a.Persona)
            .WithMany(p => p.Attendances)
            .HasForeignKey(a => a.PersonaId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Tenant>()
            .WithMany()
            .HasForeignKey(a => a.TenantId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Persona>()
            .WithMany()
            .HasForeignKey(a => a.MarkedByPersonaId)
            .OnDelete(DeleteBehavior.SetNull)
            .IsRequired(false);

        builder.HasOne(a => a.Group)
            .WithMany(g => g.Attendances)
            .HasForeignKey(a => a.GroupId)
            .OnDelete(DeleteBehavior.Restrict);

        // 🆕 RELACIÓN CON DEVICE:
        builder.HasOne(a => a.Device)
            .WithMany()
            .HasForeignKey(a => a.PhysicalDeviceId)
            .HasPrincipalKey(d => d.PhysicalDeviceId)
            .OnDelete(DeleteBehavior.Restrict);

        // Approval relationship
        builder.HasOne(a => a.ApprovedByPersona)
            .WithMany()
            .HasForeignKey(a => a.ApprovedByPersonaId)
            .OnDelete(DeleteBehavior.NoAction)
            .IsRequired(false);

        // Approval fields
        builder.Property(a => a.ApprovalReason)
            .HasMaxLength(500);

        builder.Property(a => a.ApprovalNotes)
            .HasMaxLength(1000);

        // Enums
        builder.Property(a => a.AttendanceType)
            .HasConversion<int>()
            .HasDefaultValue(AttendanceType.CheckIn);

        builder.Property(a => a.Status)
            .HasConversion<int>()
            .HasDefaultValue(AttendanceStatus.Synced);

        builder.Property(a => a.AuthenticationMethod)
            .HasConversion<int>()
            .HasDefaultValue(AuthenticationMethod.Fingerprint);

        // Índices
        builder.HasIndex(a => new { a.PersonaId, a.Timestamp })
            .HasDatabaseName("IX_Attendance_Persona_Timestamp");

        // 🆕 ÍNDICE PARA DEVICE:
        builder.HasIndex(a => a.PhysicalDeviceId);

        // Index for pending approvals query
        builder.HasIndex(a => new { a.Status, a.GroupId })
            .HasDatabaseName("IX_Attendance_Status_Group")
            .HasFilter("[Status] = 6"); // PendingApproval = 6
    }
}
