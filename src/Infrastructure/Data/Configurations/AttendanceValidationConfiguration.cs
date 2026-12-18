using CleanArchitecture.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CleanArchitecture.Infrastructure.Data.Configurations;

public class AttendanceValidationConfiguration : IEntityTypeConfiguration<AttendanceValidation>
{
    public void Configure(EntityTypeBuilder<AttendanceValidation> builder)
    {
        builder.HasKey(a => a.ValidationId);

        builder.Property(a => a.AttendanceId)
            .IsRequired();

        builder.Property(a => a.TenantId)
            .IsRequired();

        builder.Property(a => a.ValidationType)
            .HasConversion<string>()
            .HasMaxLength(50)
            .IsRequired();

        builder.Property(a => a.ValidationMessage)
            .HasMaxLength(1000)
            .IsRequired();

        builder.Property(a => a.ValidationScore)
            .HasPrecision(3, 2);

        builder.Property(a => a.ValidationDetails)
            .HasColumnType("nvarchar(max)");

        // Foreign key relationships
        builder.HasOne(a => a.Attendance)
            .WithMany()
            .HasForeignKey(a => a.AttendanceId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(a => a.Tenant)
            .WithMany()
            .HasForeignKey(a => a.TenantId)
            .OnDelete(DeleteBehavior.Restrict);

        // Indices
        builder.HasIndex(a => a.AttendanceId);
        builder.HasIndex(a => a.TenantId);
        builder.HasIndex(a => a.ValidationType);
        builder.HasIndex(a => a.IsValid);
    }
}
