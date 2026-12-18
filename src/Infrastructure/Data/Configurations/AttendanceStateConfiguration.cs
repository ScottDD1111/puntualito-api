using CleanArchitecture.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CleanArchitecture.Infrastructure.Data.Configurations;

public class AttendanceStateConfiguration : IEntityTypeConfiguration<AttendanceState>
{
    public void Configure(EntityTypeBuilder<AttendanceState> builder)
    {
        builder.HasKey(a => a.StateId);

        builder.Property(a => a.StateId)
            .ValueGeneratedOnAdd();

        builder.Property(a => a.PersonaId)
            .IsRequired();

        builder.Property(a => a.TenantId)
            .IsRequired();

        builder.Property(a => a.CurrentState)
            .HasConversion<string>()
            .HasMaxLength(30);

        builder.Property(a => a.LastUpdate)
            .IsRequired();

        builder.Property(a => a.WorkDate)
            .IsRequired();

        // Foreign key relationships
        builder.HasOne(a => a.Persona)
            .WithMany()
            .HasForeignKey(a => a.PersonaId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(a => a.Tenant)
            .WithMany()
            .HasForeignKey(a => a.TenantId)
            .OnDelete(DeleteBehavior.Restrict);

        // Default values
        builder.Property(a => a.CurrentState)
            .HasDefaultValue(Domain.Enums.AttendanceCurrentState.OUT);

        builder.Property(a => a.SessionCount)
            .HasDefaultValue(0);

        builder.Property(a => a.TotalWorkedMinutes)
            .HasDefaultValue(0);

        // Indices
        builder.HasIndex(a => a.PersonaId);
        builder.HasIndex(a => a.TenantId);
        builder.HasIndex(a => a.WorkDate);

        // Constraint: One state per person per work date
        builder.HasIndex(a => new { a.PersonaId, a.WorkDate })
            .IsUnique();
    }
}
