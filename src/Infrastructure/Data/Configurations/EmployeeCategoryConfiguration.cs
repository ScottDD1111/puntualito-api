using CleanArchitecture.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CleanArchitecture.Infrastructure.Data.Configurations;

public class EmployeeCategoryConfiguration : IEntityTypeConfiguration<EmployeeCategory>
{
    public void Configure(EntityTypeBuilder<EmployeeCategory> builder)
    {
        builder.ToTable("EmployeeCategories");

        builder.HasKey(ec => ec.EmployeeCategoryId);

        builder.Property(ec => ec.EmployeeCategoryId)
            .HasDefaultValueSql("NEWID()");

        builder.Property(ec => ec.Name)
            .IsRequired()
            .HasMaxLength(100);

        builder.Property(ec => ec.Code)
            .IsRequired()
            .HasMaxLength(20);

        builder.Property(ec => ec.Description)
            .HasMaxLength(500);

        builder.Property(ec => ec.Color)
            .HasMaxLength(7); // #FFFFFF

        builder.Property(ec => ec.Level)
            .HasDefaultValue(1);

        builder.Property(ec => ec.IsActive)
            .HasDefaultValue(true);

        // Unique constraint: Code per tenant
        builder.HasIndex(ec => new { ec.TenantId, ec.Code })
            .IsUnique()
            .HasDatabaseName("IX_EmployeeCategories_Tenant_Code");

        // Relationship: Tenant
        builder.HasOne(ec => ec.Tenant)
            .WithMany()
            .HasForeignKey(ec => ec.TenantId)
            .OnDelete(DeleteBehavior.Restrict);

        // Relationship: Personas (configured in PersonaConfiguration)
        // Relationship: HourlyRates (configured in HourlyRateConfiguration)
    }
}
