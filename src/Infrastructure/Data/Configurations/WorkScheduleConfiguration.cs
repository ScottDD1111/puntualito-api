using CleanArchitecture.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CleanArchitecture.Infrastructure.Data.Configurations;

public class WorkScheduleConfiguration : IEntityTypeConfiguration<WorkSchedule>
{
    public void Configure(EntityTypeBuilder<WorkSchedule> builder)
    {
        builder.HasKey(w => w.ScheduleId);

        builder.Property(w => w.PersonaId)
            .IsRequired();

        builder.Property(w => w.TenantId)
            .IsRequired();

        builder.Property(w => w.DayOfWeek)
            .HasConversion<int>()
            .IsRequired();

        builder.Property(w => w.StartTime)
            .IsRequired();

        builder.Property(w => w.EndTime)
            .IsRequired();

        builder.Property(w => w.EffectiveFrom)
            .IsRequired();

        // Foreign key relationships
        builder.HasOne(w => w.Persona)
            .WithMany()
            .HasForeignKey(w => w.PersonaId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(w => w.Tenant)
            .WithMany()
            .HasForeignKey(w => w.TenantId)
            .OnDelete(DeleteBehavior.Restrict);

        // Default values
        builder.Property(w => w.IsActive)
            .HasDefaultValue(true);

        // Indices
        builder.HasIndex(w => w.PersonaId);
        builder.HasIndex(w => w.TenantId);
        builder.HasIndex(w => w.DayOfWeek);
        builder.HasIndex(w => w.IsActive);

        // Composite index for efficient queries
        builder.HasIndex(w => new { w.PersonaId, w.DayOfWeek, w.IsActive });
    }
}
