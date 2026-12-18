using CleanArchitecture.Domain.Common;

namespace CleanArchitecture.Domain.Entities;

/// <summary>
/// El codigo con el que una persona activa su cuenta desde el celular.
///
/// Spec: specs/puesta-en-marcha/design.md, seccion 3.
///
/// Se reparte EN PAPEL, asi que es una credencial suelta: cualquiera que levante el papel lo
/// tiene. Por eso activar exige tambien el numero de documento, el codigo es de un solo uso,
/// vence, y se invalida tras varios intentos fallidos. Si alcanzara con el codigo, un papel
/// perdido habilitaria a fichar por otro — que es exactamente el fraude que el producto
/// existe para evitar.
/// </summary>
public class ActivationCode : BaseAuditableEntity
{
    public Guid ActivationCodeId { get; set; }

    public Guid TenantId { get; set; }
    public Guid PersonaId { get; set; }

    /// <summary>8 caracteres en mayuscula, sin 0/O ni 1/I/L.</summary>
    public required string Code { get; set; }

    public DateTime ExpiresAt { get; set; }

    /// <summary>Cuando se uso. Null = todavia sirve.</summary>
    public DateTime? UsedAt { get; set; }

    /// <summary>
    /// Lo apaga una regeneracion o el freno de fuerza bruta. Separado de UsedAt porque
    /// "lo usaron" y "lo quemamos" son cosas distintas y conviene poder distinguirlas al
    /// mirar por que alguien no puede activarse.
    /// </summary>
    public bool Invalidated { get; set; }

    public int FailedAttempts { get; set; }

    public virtual Persona? Persona { get; set; }

    public bool EstaVigente(DateTime ahoraUtc)
        => UsedAt is null && !Invalidated && ExpiresAt > ahoraUtc;

    public string Estado(DateTime ahoraUtc)
        => UsedAt is not null ? "Usado"
         : Invalidated ? "Invalidado"
         : ExpiresAt <= ahoraUtc ? "Vencido"
         : "Pendiente";
}
