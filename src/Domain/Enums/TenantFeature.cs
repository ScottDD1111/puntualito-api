namespace CleanArchitecture.Domain.Enums;

/// <summary>
/// Las features que se pueden prender y apagar por empresa.
///
/// Contrato: docs/07-contrato-feature-flags.md (carpeta padre). Cada valor corresponde a
/// una columna <c>{Nombre}Enabled</c> en la tabla Tenants y a una clave camelCase sin ese
/// sufijo en el payload del login.
///
/// Los valores arrancan en 1 a proposito: asi <c>default(TenantFeature)</c> no es una
/// feature valida y un cero accidental no se interpreta como "costos laborales".
/// </summary>
public enum TenantFeature
{
    /// <summary>Tarifas por hora, categorias de empleado y reporte de costos.</summary>
    LaborCosts = 1,

    /// <summary>Reconocimiento facial en el movil (1:1 y 1:N).</summary>
    FacialRecognition = 2,

    /// <summary>Modo SUPERVISOR_ASSISTED: un supervisor marca por su equipo.</summary>
    SupervisorMode = 3,

    /// <summary>Terminales biometricas ZKTeco, webhooks y logs de dispositivo.</summary>
    BiometricDevices = 4,

    /// <summary>Pantallas y flujo de aprobacion de horas extra.</summary>
    OvertimeApprovalWorkflow = 5,

    /// <summary>El rol DIRECTOR y sus pantallas.</summary>
    DirectorRole = 6,

    /// <summary>La API publica /api/v1/*.</summary>
    PublicApi = 7
}
