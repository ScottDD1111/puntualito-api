using CleanArchitecture.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CleanArchitecture.Infrastructure.Data.Configurations;

public class HourlyRateConfiguration : IEntityTypeConfiguration<HourlyRate>
{
    public void Configure(EntityTypeBuilder<HourlyRate> builder)
    {
        builder.HasKey(h => h.HourlyRateId);

        builder.Property(h => h.RateType)
            .HasConversion<int>()
            .IsRequired();

        builder.Property(h => h.RatePerHour)
            .HasPrecision(18, 4)
            .IsRequired();

        builder.Property(h => h.Currency)
            .HasMaxLength(3)
            .IsRequired();

        builder.Property(h => h.OvertimeAfterMinutes)
            .IsRequired(false);

        builder.Property(h => h.OvertimeMultiplier)
            .HasPrecision(5, 2)
            .IsRequired(false);

        builder.Property(h => h.Description)
            .HasMaxLength(500);

        builder.Property(h => h.IsActive)
            .HasDefaultValue(true);

        // Relationships
        builder.HasOne(h => h.Tenant)
            .WithMany()
            .HasForeignKey(h => h.TenantId)
            .OnDelete(DeleteBehavior.Restrict)
            .IsRequired();

        builder.HasOne(h => h.Group)
            .WithMany()
            .HasForeignKey(h => h.GroupId)
            .OnDelete(DeleteBehavior.Restrict)
            .IsRequired(false);

        builder.HasOne(h => h.Persona)
            .WithMany()
            .HasForeignKey(h => h.PersonaId)
            .OnDelete(DeleteBehavior.Restrict)
            .IsRequired(false);

        builder.HasOne(h => h.EmployeeCategory)
            .WithMany(ec => ec.HourlyRates)
            .HasForeignKey(h => h.EmployeeCategoryId)
            .OnDelete(DeleteBehavior.Restrict)
            .IsRequired(false);

        // Indexes for rate resolution queries
        builder.HasIndex(h => new { h.TenantId, h.RateType, h.EffectiveFrom, h.IsActive })
            .HasDatabaseName("IX_HourlyRates_Tenant_RateType_Effective");

        builder.HasIndex(h => new { h.GroupId, h.RateType, h.EffectiveFrom, h.IsActive })
            .HasDatabaseName("IX_HourlyRates_Group_RateType_Effective");

        builder.HasIndex(h => new { h.PersonaId, h.RateType, h.EffectiveFrom, h.IsActive })
            .HasDatabaseName("IX_HourlyRates_Persona_RateType_Effective");

        builder.HasIndex(h => new { h.EmployeeCategoryId, h.RateType, h.EffectiveFrom, h.IsActive })
            .HasDatabaseName("IX_HourlyRates_Category_RateType_Effective");

        builder.ToTable("HourlyRates");
    }
}
