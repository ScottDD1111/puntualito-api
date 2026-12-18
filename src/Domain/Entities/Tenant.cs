using CleanArchitecture.Domain.Common;
using CleanArchitecture.Domain.Enums;

namespace CleanArchitecture.Domain.Entities;

public class Tenant : BaseAuditableEntity
{
    public Guid TenantId { get; set; }
    public required string TenantCode { get; set; }
    public required string Name { get; set; }
    public IndustryType Industry { get; set; } = IndustryType.Services;
    public string Timezone { get; set; } = "UTC";
    public bool IsActive { get; set; } = true;
    /// <summary>
    /// Donde queda la empresa. Es la ubicacion por defecto de TODOS sus grupos.
    ///
    /// POR QUE VIVE ACA Y NO SOLO EN GroupLocations: una empresa de 10 a 100 personas tiene
    /// UNA direccion. La columna `Grupo` del Excel organiza gente (Deposito, Planta), no
    /// direcciones distintas. Teniendolo solo por grupo, el mismo dato se repetia una vez por
    /// grupo, mudarse obligaba a editar N filas, y —lo peor— un grupo creado despues de la
    /// puesta en marcha nacia sin ubicacion y su gente no podia fichar, sin que nadie avisara.
    ///
    /// Un grupo con sede propia la sobrescribe con su fila en GroupLocations. Esa tabla no
    /// desaparece: pasa a ser la excepcion en vez de la regla.
    ///
    /// Nullable porque la empresa se crea antes de la puesta en marcha, que es donde se pide.
    /// Mientras este en null el geocerco no tiene contra que validar: ver GeoValidationResult.
    /// </summary>
    public decimal? Latitude { get; set; }
    public decimal? Longitude { get; set; }

    /// <summary>Radio en metros del area de la empresa. Null usa TenantGeolocationSettings.DefaultRadiusMeters.</summary>
    public int? RadiusMeters { get; set; }

    public int MaxUsers { get; set; }
    public int MaxPersons { get; set; }

    /// <summary>
    /// Overtime igual o menor a este umbral (en minutos) se auto-aprueba.
    /// 0 = no auto-aprobar nunca (requiere aprobación manual siempre).
    /// </summary>
    public int OvertimeAutoApproveThresholdMinutes { get; set; } = 0;

    public bool OvertimeEnabled { get; set; } = true;
    public int OvertimeRoundingMinutes { get; set; } = 1;
    public OvertimeRoundingMode OvertimeRoundingMode { get; set; } = OvertimeRoundingMode.Floor;
    public int OvertimeMinimumMinutes { get; set; } = 0;
    // v1 paga las horas extra automaticamente, coherente con que el flag
    // OvertimeApprovalWorkflowEnabled nazca apagado. Antes estos defaults eran
    // true / RequiresApproval, y como CreateTenantCommandHandler no setea ningun campo
    // de overtime, toda empresa nueva quedaba esperando una aprobacion que nadie hacia
    // y el reporte de costos salia corto.
    public bool OvertimeRequiresApproval { get; set; } = false;
    public OvertimePaymentMode OvertimePaymentMode { get; set; } = OvertimePaymentMode.Automatic;

    // ============================================================
    // FEATURE FLAGS por empresa.
    //
    // Contrato congelado: docs/07-contrato-feature-flags.md (carpeta padre).
    // La clave JSON de cada flag es este nombre en camelCase SIN el sufijo
    // "Enabled": LaborCostsEnabled -> laborCosts. No hay excepciones.
    //
    // Prender o apagar uno NO requiere un release: el codigo de las siete
    // features queda siempre compilado y cableado.
    // ============================================================

    /// <summary>Tarifas por hora, categorias de empleado y reporte de costos. Unica prendida por default en v1.</summary>
    public bool LaborCostsEnabled { get; set; } = true;

    /// <summary>Reconocimiento facial en el movil (1:1 y 1:N). Al prenderlo, la app descarga el modelo TFLite.</summary>
    public bool FacialRecognitionEnabled { get; set; } = false;

    /// <summary>Modo SUPERVISOR_ASSISTED: un supervisor marca por su equipo.</summary>
    public bool SupervisorModeEnabled { get; set; } = false;

    /// <summary>Terminales biometricas ZKTeco, webhooks y logs de dispositivo.</summary>
    public bool BiometricDevicesEnabled { get; set; } = false;

    /// <summary>
    /// Pantallas y flujo de aprobacion de horas extra.
    /// OJO: no es el unico interruptor que afecta el pago de extras. Los otros tres son
    /// OvertimeEnabled, OvertimeMinimumMinutes y OvertimePaymentMode (TrackOnly fuerza
    /// payable = 0). Ver el arbol de decision en la seccion 5 del contrato.
    /// </summary>
    public bool OvertimeApprovalWorkflowEnabled { get; set; } = false;

    /// <summary>El rol DIRECTOR y sus pantallas.</summary>
    public bool DirectorRoleEnabled { get; set; } = false;

    /// <summary>La API publica /api/v1/*.</summary>
    public bool PublicApiEnabled { get; set; } = false;

    public virtual ICollection<TenantMode>? TenantModes { get; set; }
    
    public virtual ICollection<Device> Devices { get; set; } = new List<Device>();

}
