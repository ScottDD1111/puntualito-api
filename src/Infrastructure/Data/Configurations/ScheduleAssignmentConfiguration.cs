using CleanArchitecture.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CleanArchitecture.Infrastructure.Data.Configurations;

public class ScheduleAssignmentConfiguration : IEntityTypeConfiguration<ScheduleAssignment>
{
    public void Configure(EntityTypeBuilder<ScheduleAssignment> builder)
    {
        builder.HasKey(s => s.ScheduleAssignmentId);

        builder.Property(s => s.DayOfWeek)
            .HasConversion<int>()
            .IsRequired();

        builder.Property(s => s.Priority)
            .HasDefaultValue(100);

        builder.Property(s => s.IsActive)
            .HasDefaultValue(true);

        // Relationships
        builder.HasOne(s => s.Tenant)
            .WithMany()
            .HasForeignKey(s => s.TenantId)
            .OnDelete(DeleteBehavior.Restrict)
            .IsRequired();

        builder.HasOne(s => s.ShiftTemplate)
            .WithMany(st => st.Assignments)
            .HasForeignKey(s => s.ShiftTemplateId)
            .OnDelete(DeleteBehavior.Restrict)
            .IsRequired();

        builder.HasOne(s => s.Group)
            .WithMany()
            .HasForeignKey(s => s.GroupId)
            .OnDelete(DeleteBehavior.Restrict)
            .IsRequired(false);

        builder.HasOne(s => s.Persona)
            .WithMany()
            .HasForeignKey(s => s.PersonaId)
            .OnDelete(DeleteBehavior.Restrict)
            .IsRequired(false);

        // Check constraint: exactly one of GroupId or PersonaId must be set
        builder.ToTable("ScheduleAssignments", t => t.HasCheckConstraint(
            "CK_ScheduleAssignment_GroupOrPersona",
            "([GroupId] IS NOT NULL AND [PersonaId] IS NULL) OR ([GroupId] IS NULL AND [PersonaId] IS NOT NULL)"));

        // Indexes for schedule resolution
        builder.HasIndex(s => new { s.PersonaId, s.DayOfWeek, s.EffectiveFrom, s.IsActive })
            .HasDatabaseName("IX_ScheduleAssignments_Persona_Day_Effective");

        builder.HasIndex(s => new { s.GroupId, s.DayOfWeek, s.EffectiveFrom, s.IsActive })
            .HasDatabaseName("IX_ScheduleAssignments_Group_Day_Effective");

        builder.HasIndex(s => new { s.TenantId, s.IsActive })
            .HasDatabaseName("IX_ScheduleAssignments_TenantId_IsActive");
    }
}
