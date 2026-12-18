using CleanArchitecture.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CleanArchitecture.Infrastructure.Data.Configurations;

public class ShiftTemplateConfiguration : IEntityTypeConfiguration<ShiftTemplate>
{
    public void Configure(EntityTypeBuilder<ShiftTemplate> builder)
    {
        builder.HasKey(s => s.ShiftTemplateId);

        builder.Property(s => s.Name)
            .HasMaxLength(200)
            .IsRequired();

        builder.Property(s => s.Code)
            .HasMaxLength(50)
            .IsRequired();

        builder.Property(s => s.Description)
            .HasMaxLength(500);

        builder.Property(s => s.Color)
            .HasMaxLength(20);

        builder.Property(s => s.IsActive)
            .HasDefaultValue(true);

        builder.Property(s => s.EntryToleranceMinutes)
            .HasColumnName("GraceMinutesEarly")
            .HasDefaultValue(15);

        builder.Property(s => s.ExitToleranceMinutes)
            .HasColumnName("GraceMinutesLate")
            .HasDefaultValue(15);

        builder.Property(s => s.BreakMinutes)
            .HasDefaultValue(0);

        builder.Property(s => s.IsFlexible)
            .HasDefaultValue(false);

        builder.Property(s => s.MinHoursRequired)
            .HasPrecision(4, 2);

        builder.Property(s => s.RateMultiplier)
            .HasPrecision(5, 2)
            .HasDefaultValue(1.0m);

        // Relationships
        builder.HasOne(s => s.Tenant)
            .WithMany()
            .HasForeignKey(s => s.TenantId)
            .OnDelete(DeleteBehavior.Restrict)
            .IsRequired();

        // Indexes
        builder.HasIndex(s => new { s.TenantId, s.Code })
            .IsUnique()
            .HasDatabaseName("IX_ShiftTemplates_TenantId_Code");

        builder.HasIndex(s => new { s.TenantId, s.IsActive })
            .HasDatabaseName("IX_ShiftTemplates_TenantId_IsActive");

        builder.ToTable("ShiftTemplates");
    }
}
