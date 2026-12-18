using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Enums;
using System;
public class Attendance : BaseAuditableEntity
{
    public Guid ClientGeneratedId { get; set; }
    public Guid AttendanceId { get; set; }
    public Guid TenantId { get; set; }
    public Guid PersonaId { get; set; }
    public Guid GroupId { get; set; }
    public Guid? MarkedByPersonaId { get; set; }

    // ?? CAMBIAR: DeviceId ? PhysicalDeviceId
    public required string PhysicalDeviceId { get; set; }  // FK hacia Device.PhysicalDeviceId

    public Guid? LocationId { get; set; }
    public int ModeId { get; set; }
    public AttendanceType AttendanceType { get; set; } = AttendanceType.CheckIn;
    public AttendanceStatus Status { get; set; } = AttendanceStatus.Synced;
    public AuthenticationMethod AuthenticationMethod { get; set; } = CleanArchitecture.Domain.Enums.AuthenticationMethod.Fingerprint;
    public DateTime Timestamp { get; set; }
    public decimal GeoLat { get; set; }
    public decimal GeoLng { get; set; }
    public decimal GeoAccuracy { get; set; }
    public bool IsGeoValid { get; set; } = true;
    public int GeoRadiusUsed { get; set; }
    public decimal GeoDistanceMeters { get; set; }
    /// <summary>
    /// La confianza de la verificacion biometrica, o NULL si no hubo verificacion.
    ///
    /// POR QUE ES NULLABLE: antes era `decimal` y el handler la llenaba con una CONSTANTE por
    /// modo de grupo —1.0 para SELF_SERVICE, 0.95 o 0.7 para SUPERVISOR_ASSISTED— que no salia
    /// de comparar nada. En la base local habia 21 marcas afirmando confianza perfecta. El
    /// servidor NO verifica biometria: el reconocimiento facial es 100% on-device y su resultado
    /// nunca llega aca.
    ///
    /// Un numero inventado en una columna que se llama "confianza" es peor que la ausencia del
    /// dato, porque el que lo lea va a creer que algo se midio. Null dice la verdad.
    ///
    /// Queda reservada para cuando exista verificacion del lado del servidor. Si alguna vez se
    /// escribe un valor aca, tiene que venir de una comparacion que hizo ESTE proceso.
    /// </summary>
    public decimal? BiometricConfidence { get; set; }

    /// <summary>
    /// El umbral contra el que se comparo, o NULL si no hubo comparacion. Mismo motivo.
    /// </summary>
    public decimal? BiometricThresholdUsed { get; set; }

    /// <summary>
    /// Si la verificacion biometrica paso, o NULL si no hubo verificacion.
    ///
    /// Era `bool` con default `true`, o sea que TODA marca afirmaba haber pasado un control
    /// biometrico. Y no era invisible como las otras dos columnas: el frontend lo pintaba de
    /// verde en la ficha de la persona y en la tabla de asistencias, con el porcentaje de
    /// `BiometricConfidence` al lado. Un empleado que nunca puso la cara aparecia con un badge
    /// verde que decia 100%.
    ///
    /// `false` significa "se verifico y FALLO", que es una afirmacion distinta y tambien seria
    /// mentira. Por eso nullable y no `false`.
    /// </summary>
    public bool? BiometricPassed { get; set; }
    public Guid? EvidenceFileId { get; set; }
    public DateTime? SyncedAt { get; set; }
    public DateTime? DeletedAt { get; set; }
    public string? DeletionReason { get; set; }
    public Guid? DeletedByPersonaId { get; set; }

    // Approval fields (for out-of-schedule marks)
    public bool RequiresApproval { get; set; } = false;
    public string? ApprovalReason { get; set; }      // "Sin turno asignado para Domingo"
    public Guid? ApprovedByPersonaId { get; set; }
    public DateTime? ApprovedAt { get; set; }
    public string? ApprovalNotes { get; set; }       // "Horas extra autorizadas"

    // Device integration fields
    public string? DeviceLogHash { get; set; } // SHA256 for idempotency
    public DateTime? DeviceLocalTime { get; set; } // Raw timestamp from device

    // Navigation properties
    public Persona Persona { get; set; } = default!;
    public Group Group { get; set; } = default!;
    public virtual Device? Device { get; set; }
    public virtual Persona? ApprovedByPersona { get; set; }
}
