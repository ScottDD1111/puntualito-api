using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CleanArchitecture.Infrastructure.Data.Configurations;

public class TenantConfiguration : IEntityTypeConfiguration<Tenant>
{
    public void Configure(EntityTypeBuilder<Tenant> builder)
    {
        builder.HasKey(t => t.TenantId);
        
        builder.Property(t => t.TenantCode)
            .HasMaxLength(20)
            .IsRequired();
            
        builder.HasIndex(t => t.TenantCode)
            .IsUnique();
            
        builder.Property(t => t.Name)
            .HasMaxLength(200)
            .IsRequired();
            
        builder.Property(t => t.Industry)
            .HasMaxLength(50);
            
        // Misma precision que GroupLocation.Latitude: 7 decimales son ~1 cm.
        // Sin esto EF usa decimal(18,2) por defecto y una latitud se guarda con DOS decimales:
        // -34.6037 queda -34.60, unos 400 metros de error. El geocerco seguiria "funcionando"
        // contra un punto equivocado, que es la peor forma de romperse.
        builder.Property(t => t.Latitude)
            .HasPrecision(10, 7);

        builder.Property(t => t.Longitude)
            .HasPrecision(10, 7);

        builder.Property(t => t.Timezone)
            .HasMaxLength(50)
            .HasDefaultValue("UTC");
        
        builder.Property(t => t.Industry)
            .HasConversion<int>()
            .HasDefaultValue(IndustryType.Services);

        builder.Property(t => t.OvertimeAutoApproveThresholdMinutes)
            .HasDefaultValue(0);

        builder.Property(t => t.OvertimeEnabled).HasDefaultValue(true);
        builder.Property(t => t.OvertimeRoundingMinutes).HasDefaultValue(1);
        builder.Property(t => t.OvertimeRoundingMode).HasDefaultValue(OvertimeRoundingMode.Floor).HasConversion<int>();
        builder.Property(t => t.OvertimeMinimumMinutes).HasDefaultValue(0);
        // v1: las horas extra se pagan automaticamente. OvertimePaymentMode no tenia
        // default declarado (era la unica propiedad de overtime sin uno), asi que el
        // modelo de EF y la columna podian discrepar.
        builder.Property(t => t.OvertimeRequiresApproval).HasDefaultValue(false);

        builder.Property(t => t.OvertimePaymentMode)
            .HasDefaultValue(OvertimePaymentMode.Automatic)
            .HasConversion<int>();

        // ============================================================
        // FEATURE FLAGS — ver docs/07-contrato-feature-flags.md
        // ============================================================
        builder.Property(t => t.LaborCostsEnabled).HasDefaultValue(true);
        builder.Property(t => t.FacialRecognitionEnabled).HasDefaultValue(false);
        builder.Property(t => t.SupervisorModeEnabled).HasDefaultValue(false);
        builder.Property(t => t.BiometricDevicesEnabled).HasDefaultValue(false);
        builder.Property(t => t.OvertimeApprovalWorkflowEnabled).HasDefaultValue(false);
        builder.Property(t => t.DirectorRoleEnabled).HasDefaultValue(false);
        builder.Property(t => t.PublicApiEnabled).HasDefaultValue(false);
    }
}
