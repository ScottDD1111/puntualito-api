// ===============================================================================
// 7. PersonBiometricSettings.cs - Configuración biométrica personalizada por persona
// ===============================================================================
using CleanArchitecture.Domain.Common;

namespace CleanArchitecture.Domain.Entities;

public class PersonBiometricSettings : BaseAuditableEntity
{
    public Guid SettingId { get; set; }
    public Guid TenantId { get; set; }
    public Guid PersonaId { get; set; }
    public decimal? CustomFacialThreshold { get; set; }
    public decimal? CustomDeviceBiometricThreshold { get; set; }
    public bool RequireHighConfidence { get; set; } = false;
    public bool AllowFallbackToPin { get; set; } = true;
    public int MaxDailyFailedAttempts { get; set; } = 10;
    public string? BiometricTemplate { get; set; } // Datos biométricos encriptados

    // Navigation properties
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Persona Persona { get; set; } = null!;
}
