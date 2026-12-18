using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CleanArchitecture.Infrastructure.Data.Configurations;

public class LeaveRequestConfiguration : IEntityTypeConfiguration<LeaveRequest>
{
    public void Configure(EntityTypeBuilder<LeaveRequest> builder)
    {
        builder.HasKey(lr => lr.RequestId);

        builder.Property(lr => lr.LeaveType)
            .HasMaxLength(50)
            .IsRequired();

        builder.Property(lr => lr.Reason)
            .HasMaxLength(1000)
            .IsRequired();

        builder.Property(lr => lr.Status)
            .HasConversion<int>()
            .IsRequired();

        builder.Property(lr => lr.ApprovalComments)
            .HasMaxLength(1000);

        // Índices
        builder.HasIndex(lr => new { lr.TenantId, lr.PersonaId, lr.StartDate });
        builder.HasIndex(lr => new { lr.TenantId, lr.Status });

        // Relaciones
        builder.HasOne(lr => lr.Tenant)
            .WithMany()
            .HasForeignKey(lr => lr.TenantId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(lr => lr.Persona)
            .WithMany()
            .HasForeignKey(lr => lr.PersonaId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(lr => lr.RequestedByPersona)
            .WithMany()
            .HasForeignKey(lr => lr.RequestedByPersonaId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(lr => lr.ApprovedByPersona)
            .WithMany()
            .HasForeignKey(lr => lr.ApprovedByPersonaId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(lr => lr.EvidenceFile)
            .WithMany()
            .HasForeignKey(lr => lr.EvidenceFileId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.ToTable("LeaveRequests");
    }
}
