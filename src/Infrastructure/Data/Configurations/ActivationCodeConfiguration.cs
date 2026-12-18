using CleanArchitecture.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CleanArchitecture.Infrastructure.Data.Configurations;

public class ActivationCodeConfiguration : IEntityTypeConfiguration<ActivationCode>
{
    public void Configure(EntityTypeBuilder<ActivationCode> builder)
    {
        builder.HasKey(a => a.ActivationCodeId);

        builder.Property(a => a.Code)
            .HasMaxLength(16)
            .IsRequired();

        // UNICO GLOBAL, no por empresa. La activacion es anonima: el celular manda codigo y
        // documento, sin decir de que empresa es. Con un indice por (TenantId, Code) esa
        // busqueda no tendria indice util y, peor, el mismo codigo podria existir en dos
        // empresas y habria que desempatar con el documento. Con 31 caracteres y largo 8 el
        // espacio es de ~8.5e11: la unicidad global no cuesta nada.
        builder.HasIndex(a => a.Code)
            .IsUnique();

        // Para listar los codigos de una persona y para regenerar.
        builder.HasIndex(a => a.PersonaId);

        builder.Property(a => a.Invalidated).HasDefaultValue(false);
        builder.Property(a => a.FailedAttempts).HasDefaultValue(0);

        builder.HasOne(a => a.Persona)
            .WithMany()
            .HasForeignKey(a => a.PersonaId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
