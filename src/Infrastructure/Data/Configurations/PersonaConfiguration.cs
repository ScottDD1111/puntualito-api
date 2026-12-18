using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CleanArchitecture.Infrastructure.Data.Configurations;

public class PersonaConfiguration : IEntityTypeConfiguration<Persona>
{
    public void Configure(EntityTypeBuilder<Persona> builder)
    {
        builder.HasKey(p => p.PersonaId);

        // === EXTERNAL IDENTIFIERS ===
        builder.Property(p => p.ExternalId)
            .HasMaxLength(255);

        builder.Property(p => p.EmployeeNumber)
            .HasMaxLength(50);

        // === PERSONAL DATA ===
        builder.Property(p => p.FirstName)
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(p => p.LastName)
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(p => p.DocumentNumber)
            .HasMaxLength(50);

        builder.Property(p => p.Position)
            .HasMaxLength(100);

        builder.Property(p => p.PhoneNumber)
            .HasMaxLength(50);

        // === ORGANIZATIONAL HIERARCHY ===
        builder.Property(p => p.Department)
            .HasMaxLength(100);

        builder.Property(p => p.CostCenter)
            .HasMaxLength(50);

        // === EMPLOYMENT DATA ===
        builder.Property(p => p.EmploymentType)
            .HasMaxLength(20)
            .HasDefaultValue("FULL_TIME");

        // === LOCALIZATION ===
        builder.Property(p => p.Locale)
            .HasMaxLength(10)
            .HasDefaultValue("es-AR");

        builder.Property(p => p.Timezone)
            .HasMaxLength(50)
            .HasDefaultValue("America/Argentina/Buenos_Aires");

        // === CREDENTIALS ===
        builder.Property(p => p.HasCredentials)
            .HasDefaultValue(false);

        builder.Property(p => p.Username)
            .HasMaxLength(100);

        builder.Property(p => p.Email)
            .HasMaxLength(255);

        builder.Property(p => p.PasswordHash)
            .HasMaxLength(500);

        builder.Property(p => p.PasswordSalt)
            .HasMaxLength(256);

        // === ACCESS CONTROL ===
        builder.Property(p => p.CanMarkOwnAttendance)
            .HasDefaultValue(false);

        builder.Property(p => p.HasMobileAccess)
            .HasDefaultValue(false);

        // === DEVICE ===
        builder.Property(p => p.DeviceAssignedId)
            .HasMaxLength(100);

        builder.Property(p => p.ConfigurationSent)
            .HasDefaultValue(false);

        // === ENROLLMENT/BIOMETRICS ===
        builder.Property(p => p.EnrollmentStatus)
            .HasConversion<int>()
            .HasDefaultValue(EnrollmentStatus.Pending);

        builder.Property(p => p.ProfilePhotoUrl)
            .HasMaxLength(500);

        builder.Property(p => p.ThumbnailUrl)
            .HasMaxLength(500);

        builder.Property(p => p.PhotoFileHash)
            .HasMaxLength(100);

        builder.Property(p => p.EnrollmentMethod)
            .HasMaxLength(50);

        builder.Property(p => p.PinCode)
            .HasMaxLength(500);

        // === FLAGS ===
        builder.Property(p => p.IsActive)
            .HasDefaultValue(true);

        // === RELATIONSHIPS ===

        // Tenant (optional for SUPER_ADMIN)
        builder.HasOne(p => p.Tenant)
            .WithMany()
            .HasForeignKey(p => p.TenantId)
            .OnDelete(DeleteBehavior.Restrict);

        // Group (optional for ADMIN/DIRECTOR)
        builder.HasOne(p => p.Group)
            .WithMany(g => g.Members)
            .HasForeignKey(p => p.GroupId)
            .OnDelete(DeleteBehavior.Restrict);

        // Manager (self-referential)
        builder.HasOne(p => p.Manager)
            .WithMany(p => p.DirectReports)
            .HasForeignKey(p => p.ManagerId)
            .OnDelete(DeleteBehavior.Restrict);

        // EnrolledBy (self-referential) - NoAction to avoid cascade cycles
        builder.HasOne(p => p.EnrolledByPersona)
            .WithMany()
            .HasForeignKey(p => p.EnrolledBy)
            .OnDelete(DeleteBehavior.NoAction);

        // Device (1:1 relationship)
        builder.HasOne(p => p.AssignedDevice)
            .WithOne(d => d.AssignedPersona)
            .HasForeignKey<Persona>(p => p.DeviceAssignedId)
            .HasPrincipalKey<Device>(d => d.PhysicalDeviceId)
            .OnDelete(DeleteBehavior.SetNull);

        // PersonaRoles (1:Many)
        builder.HasMany(p => p.PersonaRoles)
            .WithOne(pr => pr.Persona)
            .HasForeignKey(pr => pr.PersonaId)
            .OnDelete(DeleteBehavior.Cascade);

        // EmployeeCategory (optional)
        builder.HasOne(p => p.EmployeeCategory)
            .WithMany(ec => ec.Personas)
            .HasForeignKey(p => p.EmployeeCategoryId)
            .OnDelete(DeleteBehavior.SetNull);

        // === INDEXES ===

        // Search by tenant + email (login)
        builder.HasIndex(p => new { p.TenantId, p.Email })
            .IsUnique()
            .HasFilter("[Email] IS NOT NULL");

        // Search by tenant + username (alternative login)
        builder.HasIndex(p => new { p.TenantId, p.Username })
            .IsUnique()
            .HasFilter("[Username] IS NOT NULL");

        // Search by external ID (SCIM integrations)
        builder.HasIndex(p => new { p.TenantId, p.ExternalId })
            .IsUnique()
            .HasFilter("[ExternalId] IS NOT NULL");

        // Search by employee number (payroll)
        builder.HasIndex(p => new { p.TenantId, p.EmployeeNumber })
            .IsUnique()
            .HasFilter("[EmployeeNumber] IS NOT NULL");

        // Unique document number per tenant
        builder.HasIndex(p => new { p.TenantId, p.DocumentNumber })
            .IsUnique()
            .HasFilter("[DocumentNumber] IS NOT NULL");

        // Manager hierarchy
        builder.HasIndex(p => p.ManagerId);

        // Filter by group (common in queries)
        builder.HasIndex(p => new { p.TenantId, p.GroupId });

        // Filter by active status
        builder.HasIndex(p => new { p.TenantId, p.IsActive });

        // Filter by enrollment status
        builder.HasIndex(p => p.EnrollmentStatus);

        // Unique device assignment
        builder.HasIndex(p => p.DeviceAssignedId)
            .IsUnique()
            .HasFilter("[DeviceAssignedId] IS NOT NULL");
    }
}
