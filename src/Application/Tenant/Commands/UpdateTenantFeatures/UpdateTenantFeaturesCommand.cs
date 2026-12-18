using CleanArchitecture.Application.Personas.Dtos;
using MediatR;

namespace CleanArchitecture.Application.Tenants.Commands.UpdateTenantFeatures;

/// <summary>
/// Prende y apaga feature flags de una empresa. Solo SUPER_ADMIN.
///
/// Los 7 campos son nullable a proposito: null significa "no tocar". Asi el panel puede
/// mandar un solo flag sin tener que reenviar el estado completo, y dos pedidos
/// concurrentes sobre flags distintos no se pisan entre si.
///
/// Contrato: docs/07-contrato-feature-flags.md (carpeta padre).
/// </summary>
public record UpdateTenantFeaturesCommand : IRequest<UpdateTenantFeaturesResult>
{
    public Guid TenantId { get; init; }

    public bool? LaborCosts { get; init; }
    public bool? FacialRecognition { get; init; }
    public bool? SupervisorMode { get; init; }
    public bool? BiometricDevices { get; init; }
    public bool? OvertimeApprovalWorkflow { get; init; }
    public bool? DirectorRole { get; init; }
    public bool? PublicApi { get; init; }

    /// <summary>
    /// Desde que fecha reprocesar los resumenes que quedaron esperando aprobacion, cuando
    /// se apaga OvertimeApprovalWorkflow. Default: 90 dias atras, que es el limite de
    /// historial que ya usa el resto del sistema.
    ///
    /// Esta acotado a proposito: sin limite, una empresa con anos de historial dispararia
    /// miles de recalculos en un solo request.
    /// </summary>
    public DateOnly? BackfillFrom { get; init; }
}

public class UpdateTenantFeaturesResult
{
    public bool IsSuccess { get; set; }

    /// <summary>
    /// Los motivos por los que NO se pudo aplicar el cambio. Se devuelven TODOS juntos y
    /// no solo el primero: si el panel apaga dos features y las dos tienen bloqueantes,
    /// el admin tiene que ver los dos problemas de una, no descubrirlos de a uno.
    /// </summary>
    public List<string> Blockers { get; set; } = new();

    /// <summary>El estado final de los 7 flags. Null si no se aplico nada.</summary>
    public TenantFeaturesDto? Features { get; set; }

    /// <summary>Que efectos colaterales se aplicaron, para que queden visibles.</summary>
    public List<string> SideEffects { get; set; } = new();

    /// <summary>
    /// Cuantos resumenes diarios se reprocesaron al apagar la aprobacion de horas extra.
    /// Se devuelve porque toca plata: el admin tiene que poder ver que la operacion
    /// efectivamente alcanzo a los dias pendientes, y cuantos.
    /// </summary>
    public int ReprocessedSummaries { get; set; }

    /// <summary>
    /// Cuantos logs crudos de dispositivos se procesaron al prender BiometricDevices.
    /// Son marcas reales que llegaron mientras la feature estaba apagada: el webhook las
    /// guardo sin convertir justamente para que no se perdieran.
    /// </summary>
    public int ReprocessedDeviceLogs { get; set; }

    public static UpdateTenantFeaturesResult Blocked(List<string> blockers) =>
        new() { IsSuccess = false, Blockers = blockers };

    public static UpdateTenantFeaturesResult Success(
        TenantFeaturesDto features, List<string> sideEffects,
        int reprocessed = 0, int reprocessedDeviceLogs = 0) =>
        new()
        {
            IsSuccess = true,
            Features = features,
            SideEffects = sideEffects,
            ReprocessedSummaries = reprocessed,
            ReprocessedDeviceLogs = reprocessedDeviceLogs
        };
}
