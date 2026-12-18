using CleanArchitecture.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CleanArchitecture.Infrastructure.Data.Configurations;

public class PersonAuthMethodConfiguration : IEntityTypeConfiguration<PersonAuthMethod>
{
    public void Configure(EntityTypeBuilder<PersonAuthMethod> builder)
    {
        builder.HasKey(pam => pam.Id);

        builder.Property(pam => pam.AuthMethod)
            .HasConversion<string>()
            .HasMaxLength(50)
            .IsRequired();

        builder.Property(pam => pam.IsEnabled)
            .HasDefaultValue(true);

        builder.Property(pam => pam.IsPrimary)
            .HasDefaultValue(false);

        builder.Property(pam => pam.AuthData)
            .HasMaxLength(1000); // Para hashes largos

        builder.Property(pam => pam.FailedAttempts)
            .HasDefaultValue(0);

        // Índices
        builder.HasIndex(pam => new { pam.PersonaId, pam.AuthMethod })
            .IsUnique();

        // Relaciones
        builder.HasOne(pam => pam.Tenant)
            .WithMany()
            .HasForeignKey(pam => pam.TenantId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(pam => pam.Persona)
            .WithMany()
            .HasForeignKey(pam => pam.PersonaId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.ToTable("PersonAuthMethods");
    }
}
