using CleanArchitecture.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CleanArchitecture.Infrastructure.Data.Configurations;

public class DailyAttendanceSummaryConfiguration : IEntityTypeConfiguration<DailyAttendanceSummary>
{
    public void Configure(EntityTypeBuilder<DailyAttendanceSummary> builder)
    {
        builder.HasKey(d => d.DailyAttendanceSummaryId);

        builder.Property(d => d.ResolutionSource)
            .HasMaxLength(20);

        builder.Property(d => d.MinutesWorked)
            .HasDefaultValue(0);

        builder.Property(d => d.MinutesRegular)
            .HasDefaultValue(0);

        builder.Property(d => d.MinutesOvertimePre)
            .HasDefaultValue(0);

        builder.Property(d => d.MinutesOvertimePost)
            .HasDefaultValue(0);

        builder.Property(d => d.MinutesLate)
            .HasDefaultValue(0);

        builder.Property(d => d.MinutesEarly)
            .HasDefaultValue(0);

        builder.Property(d => d.MinutesOvertime)
            .HasDefaultValue(0);

        builder.Property(d => d.WasAbsent)
            .HasDefaultValue(false);

        builder.Property(d => d.WasOnTime)
            .HasDefaultValue(false);

        builder.Property(d => d.WasLate)
            .HasDefaultValue(false);

        builder.Property(d => d.WasExcused)
            .HasDefaultValue(false);

        builder.Property(d => d.IsScheduledToWork)
            .HasDefaultValue(false);

        builder.Property(d => d.MinutesOvertimePayable).HasDefaultValue(0);
        builder.Property(d => d.MinutesOvertimeApproved).HasDefaultValue(0);

        // Overtime approval
        builder.Property(d => d.HasPendingOvertimeApproval)
            .HasDefaultValue(false);

        builder.Property(d => d.OvertimeApproved)
            .HasDefaultValue(false);

        builder.Property(d => d.OvertimeApprovalNotes)
            .HasMaxLength(500);

        // Snapshot defaults — map renamed properties to existing columns
        builder.Property(d => d.SnapshotEntryToleranceMinutes)
            .HasColumnName("SnapshotGraceMinutesEarly")
            .HasDefaultValue(0);

        builder.Property(d => d.SnapshotExitToleranceMinutes)
            .HasColumnName("SnapshotGraceMinutesLate")
            .HasDefaultValue(0);

        builder.Property(d => d.SnapshotBreakMinutes)
            .HasDefaultValue(0);

        builder.Property(d => d.SnapshotRateMultiplier)
            .HasPrecision(5, 2)
            .HasDefaultValue(1.0m);

        builder.Property(d => d.SnapshotIsFlexible)
            .HasDefaultValue(false);

        builder.Property(d => d.SnapshotMinHoursRequired)
            .HasPrecision(5, 2)
            .HasDefaultValue(0m);

        builder.Property(d => d.SnapshotCrossesMidnight)
            .HasDefaultValue(false);

        // Relationships
        builder.HasOne(d => d.Tenant)
            .WithMany()
            .HasForeignKey(d => d.TenantId)
            .OnDelete(DeleteBehavior.Restrict)
            .IsRequired();

        builder.HasOne(d => d.Persona)
            .WithMany()
            .HasForeignKey(d => d.PersonaId)
            .OnDelete(DeleteBehavior.Cascade)
            .IsRequired();

        builder.HasOne(d => d.ResolvedShiftTemplate)
            .WithMany()
            .HasForeignKey(d => d.ResolvedShiftTemplateId)
            .OnDelete(DeleteBehavior.Restrict)
            .IsRequired(false);

        // Indexes
        builder.HasIndex(d => new { d.PersonaId, d.WorkDate })
            .IsUnique()
            .HasDatabaseName("IX_DailyAttendanceSummary_Persona_Date");

        builder.HasIndex(d => new { d.TenantId, d.WorkDate, d.WasAbsent })
            .HasDatabaseName("IX_DailyAttendanceSummary_Tenant_Date_Absent");

        builder.HasIndex(d => new { d.TenantId, d.WorkDate, d.WasLate })
            .HasDatabaseName("IX_DailyAttendanceSummary_Tenant_Date_Late");

        builder.ToTable("DailyAttendanceSummaries");
    }
}
