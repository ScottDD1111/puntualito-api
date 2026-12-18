using CleanArchitecture.Domain.Common;
using CleanArchitecture.Domain.Enums;

namespace CleanArchitecture.Domain.Entities;

public class TenantGeolocationSettings : BaseAuditableEntity
{
    // Valores fijos del sistema (no configurables por tenant)
    public const int SystemMinAllowedRadius = 50;
    public const int SystemMaxAllowedRadius = 2000;
    /// <summary>
    /// A partir de que margen de error una lectura de GPS se considera inservible.
    ///
    /// NO es un filtro de calidad: la imprecision normal se maneja como tolerancia sobre la
    /// distancia (ver AttendanceValidationService). Esto es la guarda para lecturas que no
    /// dicen nada, y contra degradar el GPS a proposito para fichar desde cualquier lado.
    ///
    /// Estaba en 50 m, que es la MITAD de lo que un Android reporta de rutina adentro de un
    /// galpon o en planta baja (30-80 m). Con eso, el empleado parado en la puerta quedaba
    /// señalado todos los dias. 250 m deja pasar el uso normal en interiores y sigue
    /// descartando lo que ya es ruido.
    /// </summary>
    public const decimal SystemGeoAccuracyThreshold = 250.00m;

    public int SettingId { get; set; }
    public Guid TenantId { get; set; }
    public int DefaultRadiusMeters { get; set; } = 500;
    public bool AllowCustomRadiusByGroup { get; set; } = true;
    public Guid? UpdatedBy { get; set; }

    // Campos legacy (mantenidos para compatibilidad con BD existente)
    public bool StrictValidation { get; set; } = false;   // ver ValidationMode: el default del sistema es Permissive
    public bool RequireGeoValidation { get; set; } = true;
    public int MinAllowedRadius { get; set; } = SystemMinAllowedRadius;
    public int MaxAllowedRadius { get; set; } = SystemMaxAllowedRadius;
    public decimal GeoAccuracyThreshold { get; set; } = SystemGeoAccuracyThreshold;

    /// <summary>
    /// Propiedad simplificada que mapea a/desde los campos legacy
    /// </summary>
    public GeoValidationMode ValidationMode
    {
        get
        {
            if (!RequireGeoValidation) return GeoValidationMode.Disabled;
            return StrictValidation ? GeoValidationMode.Strict : GeoValidationMode.Permissive;
        }
        set
        {
            switch (value)
            {
                case GeoValidationMode.Disabled:
                    RequireGeoValidation = false;
                    StrictValidation = false;
                    break;
                case GeoValidationMode.Permissive:
                    RequireGeoValidation = true;
                    StrictValidation = false;
                    break;
                case GeoValidationMode.Strict:
                    RequireGeoValidation = true;
                    StrictValidation = true;
                    break;
            }
        }
    }

    // Navigation property
    public virtual Tenant Tenant { get; set; } = null!;
}
