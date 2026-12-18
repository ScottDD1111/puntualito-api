using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Personas.Dtos;
using CleanArchitecture.Application.Tenants.Common;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Application.Tenants.Commands.UpdateTenantFeatures;

/// <summary>
/// Contrato: docs/07-contrato-feature-flags.md secciones 5 y 8 (carpeta padre).
///
/// Todo —flags, politica de overtime y la fila de TenantMode— se escribe en un unico
/// SaveChangesAsync. Si el flag quedara escrito y el efecto colateral fallara, la empresa
/// terminaria en un estado incoherente: por ejemplo con SupervisorMode prendido pero sin
/// la fila de TenantMode que lo habilita de verdad.
/// </summary>
public class UpdateTenantFeaturesCommandHandler
    : IRequestHandler<UpdateTenantFeaturesCommand, UpdateTenantFeaturesResult>
{
    private const string SupervisorAssistedModeKey = "SUPERVISOR_ASSISTED";

    private readonly IApplicationDbContext _context;
    private readonly ICurrentUserService _currentUser;
    private readonly IRolePermissionService _permissions;
    private readonly IAppLogger _logger;
    private readonly IDailyAttendanceService _dailyAttendance;
    private readonly IDeviceAttendanceProcessor _deviceProcessor;

    public UpdateTenantFeaturesCommandHandler(
        IApplicationDbContext context,
        ICurrentUserService currentUser,
        IRolePermissionService permissions,
        IAppLogger logger,
        IDailyAttendanceService dailyAttendance,
        IDeviceAttendanceProcessor deviceProcessor)
    {
        _context = context;
        _currentUser = currentUser;
        _permissions = permissions;
        _logger = logger;
        _dailyAttendance = dailyAttendance;
        _deviceProcessor = deviceProcessor;
    }

    public async Task<UpdateTenantFeaturesResult> Handle(
        UpdateTenantFeaturesCommand request,
        CancellationToken cancellationToken)
    {
        await EnsureSuperAdminAsync(cancellationToken);

        var tenant = await _context.Tenants
            .FirstOrDefaultAsync(t => t.TenantId == request.TenantId, cancellationToken);

        if (tenant is null)
        {
            return UpdateTenantFeaturesResult.Blocked(new List<string> { "La empresa no existe" });
        }

        // --- Validaciones de apagado, TODAS antes de escribir nada ---
        var blockers = await CollectBlockersAsync(request, tenant, cancellationToken);
        if (blockers.Count > 0)
        {
            _logger.LogWarning("UpdateTenantFeatures rechazado para {TenantId}: {Blockers}",
                typeof(UpdateTenantFeaturesCommandHandler), tenant.TenantId, string.Join(" | ", blockers));

            return UpdateTenantFeaturesResult.Blocked(blockers);
        }

        var sideEffects = new List<string>();

        // --- Los flags simples ---
        if (request.LaborCosts.HasValue) tenant.LaborCostsEnabled = request.LaborCosts.Value;
        if (request.FacialRecognition.HasValue) tenant.FacialRecognitionEnabled = request.FacialRecognition.Value;
        if (request.DirectorRole.HasValue) tenant.DirectorRoleEnabled = request.DirectorRole.Value;
        if (request.PublicApi.HasValue) tenant.PublicApiEnabled = request.PublicApi.Value;
        if (request.BiometricDevices.HasValue) tenant.BiometricDevicesEnabled = request.BiometricDevices.Value;

        // --- SupervisorMode: el flag Y la fila de TenantMode ---
        if (request.SupervisorMode.HasValue)
        {
            tenant.SupervisorModeEnabled = request.SupervisorMode.Value;
            await UpsertSupervisorTenantModeAsync(
                tenant.TenantId, request.SupervisorMode.Value, sideEffects, cancellationToken);
        }

        // --- OvertimeApprovalWorkflow: el flag Y la politica, coherentes ---
        if (request.OvertimeApprovalWorkflow.HasValue)
        {
            tenant.OvertimeApprovalWorkflowEnabled = request.OvertimeApprovalWorkflow.Value;
            TenantOvertimePolicy.Apply(tenant, request.OvertimeApprovalWorkflow.Value, sideEffects);
        }

        await _context.SaveChangesAsync(cancellationToken);

        // --- Backfill de los resumenes que quedaron esperando aprobacion ---
        //
        // VA DESPUES DEL SaveChangesAsync, y el orden no es un detalle de estilo.
        // DailyAttendanceService lee la politica de overtime del tenant con una consulta
        // PROYECTADA, que va a la base y no al change tracker. Si esto corriera antes de
        // guardar, leeria la politica VIEJA y recalcularia con el criterio que acabamos
        // de cambiar.
        var reprocessed = 0;
        if (request.OvertimeApprovalWorkflow == false)
        {
            reprocessed = await ReprocessPendingOvertimeAsync(
                tenant.TenantId, request.BackfillFrom, sideEffects, cancellationToken);
        }

        // Al PRENDER los dispositivos, procesar las marcas que llegaron mientras estaba
        // apagado. El webhook las guardo sin convertir justamente para esto.
        var reprocessedDeviceLogs = 0;
        if (request.BiometricDevices == true)
        {
            reprocessedDeviceLogs = await ReprocessPendingDeviceLogsAsync(
                tenant.TenantId, request.BackfillFrom, sideEffects, cancellationToken);
        }

        _logger.LogInformation(
            "Feature flags actualizados para {TenantId}. Efectos: {SideEffects}. Resumenes reprocesados: {Count}",
            typeof(UpdateTenantFeaturesCommandHandler), tenant.TenantId,
            sideEffects.Count == 0 ? "ninguno" : string.Join(" | ", sideEffects), reprocessed);

        return UpdateTenantFeaturesResult.Success(
            TenantFeaturesDto.From(tenant), sideEffects, reprocessed, reprocessedDeviceLogs);
    }

    /// <summary>
    /// Apagar una feature puede dejar a la empresa sin poder operar. Estas validaciones no
    /// son una recomendacion: son parte del comando.
    /// </summary>
    private async Task<List<string>> CollectBlockersAsync(
        UpdateTenantFeaturesCommand request,
        Domain.Entities.Tenant tenant,
        CancellationToken cancellationToken)
    {
        var blockers = new List<string>();

        // SupervisorMode: si hay grupos usandolo, sus personas sin CanMarkOwnAttendance
        // se quedarian sin forma de fichar.
        if (request.SupervisorMode == false && tenant.SupervisorModeEnabled)
        {
            var gruposAfectados = await _context.Groups
                .Where(g => g.TenantId == tenant.TenantId
                            && g.ModeKey == SupervisorAssistedModeKey
                            && g.IsActive
                            && !g.Archived)
                .Select(g => g.Name)
                .ToListAsync(cancellationToken);

            if (gruposAfectados.Count > 0)
            {
                // Se nombran los grupos: "hay grupos usandolo" obliga al admin a buscar
                // cuales, y la pantalla de grupos no filtra por modo.
                blockers.Add(
                    $"No se puede apagar el modo supervisor: {gruposAfectados.Count} grupo(s) lo " +
                    $"estan usando ({string.Join(", ", gruposAfectados)}). Cambialos a " +
                    "autoservicio primero, o sus integrantes se quedan sin poder fichar.");
            }
        }

        // BiometricDevices: si hay un terminal activo, dejaria de recibir marcas.
        if (request.BiometricDevices == false && tenant.BiometricDevicesEnabled)
        {
            var dispositivos = await _context.Devices
                .Where(d => d.TenantId == tenant.TenantId && d.IsActive && !d.Archived)
                .Select(d => d.PhysicalDeviceId)
                .ToListAsync(cancellationToken);

            if (dispositivos.Count > 0)
            {
                blockers.Add(
                    $"No se puede apagar la integracion de dispositivos: hay {dispositivos.Count} " +
                    $"terminal(es) activo(s) ({string.Join(", ", dispositivos)}). Desactivalos " +
                    "primero.");
            }
        }

        return blockers;
    }

    /// <summary>
    /// No alcanza con el booleano del Tenant: GroupModeService lee la tabla TenantModes
    /// para saber que modos ofrece la empresa. Si solo se escribiera el flag, el modo
    /// seguiria apareciendo como disponible.
    /// </summary>
    private async Task UpsertSupervisorTenantModeAsync(
        Guid tenantId,
        bool enabled,
        List<string> sideEffects,
        CancellationToken cancellationToken)
    {
        var mode = await _context.Modes
            .FirstOrDefaultAsync(m => m.ModeKey == SupervisorAssistedModeKey, cancellationToken);

        if (mode is null)
        {
            // El catalogo de modos lo siembra SystemDataSeeder. Si falta, es un problema
            // de datos del sistema y no algo que este comando deba crear.
            sideEffects.Add($"ATENCION: no existe el modo {SupervisorAssistedModeKey} en el catalogo.");
            return;
        }

        var tenantMode = await _context.TenantModes
            .FirstOrDefaultAsync(tm => tm.TenantId == tenantId && tm.ModeId == mode.ModeId, cancellationToken);

        if (tenantMode is null)
        {
            if (!enabled)
            {
                return; // nada que apagar
            }

            _context.TenantModes.Add(new TenantMode
            {
                TenantId = tenantId,
                ModeId = mode.ModeId,
                IsEnabled = true,
                Priority = 1
            });
            sideEffects.Add($"Se habilito el modo {SupervisorAssistedModeKey} para la empresa.");
            return;
        }

        if (tenantMode.IsEnabled != enabled)
        {
            tenantMode.IsEnabled = enabled;
            sideEffects.Add(enabled
                ? $"Se habilito el modo {SupervisorAssistedModeKey} para la empresa."
                : $"Se deshabilito el modo {SupervisorAssistedModeKey} para la empresa.");
        }
    }

    /// <summary>
    /// Reprocesa los resumenes diarios que quedaron esperando una aprobacion que ya no
    /// tiene pantalla donde hacerse.
    ///
    /// Si esto no corriera, el dato quedaria asi: el flag apagado, la politica en pago
    /// automatico, y los dias pendientes con MinutesOvertimePayable calculado pero
    /// MinutesOvertimeApproved en cero. O sea horas extra trabajadas que nunca se pagan,
    /// sin que nadie se entere, porque nada vuelve a mirar esos dias:
    /// GetGroupDetailQuery solo recalcula los dias que NO tienen resumen.
    ///
    /// Se usa IDailyAttendanceService y NO un UPDATE en SQL a proposito: el servicio
    /// aplica la politica real, respeta los snapshots del turno y recalcula los minutos
    /// con las mismas reglas que el resto del sistema. Duplicar esa logica en SQL seria
    /// garantizar que las dos versiones se separen con el tiempo.
    ///
    /// Y es idempotente por construccion: despues del primer pase los resumenes dejan de
    /// cumplir la condicion de busqueda, asi que un segundo pase encuentra cero.
    /// </summary>
    private async Task<int> ReprocessPendingOvertimeAsync(
        Guid tenantId,
        DateOnly? backfillFrom,
        List<string> sideEffects,
        CancellationToken cancellationToken)
    {
        // Sin fecha explicita: 90 dias, que es el limite de historial que ya usa el resto
        // del sistema. Sin acotar, una empresa con anos de datos dispararia miles de
        // recalculos en un solo request.
        var desde = backfillFrom ?? DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-90));

        // Solo los PENDIENTES. Un resumen con aprobacion o rechazo explicito
        // (OvertimeApprovedByPersonaId no null) es una decision humana y no se toca.
        var pendientes = await _context.DailyAttendanceSummaries
            .AsNoTracking()
            .Where(s => s.TenantId == tenantId
                        && s.WorkDate >= desde
                        && s.HasPendingOvertimeApproval
                        && s.OvertimeApprovedByPersonaId == null)
            .Select(s => new { s.PersonaId, s.WorkDate })
            .ToListAsync(cancellationToken);

        if (pendientes.Count == 0)
        {
            return 0;
        }

        var reprocesados = 0;
        var fallidos = 0;

        foreach (var pendiente in pendientes)
        {
            try
            {
                await _dailyAttendance.RecalculateSummaryAsync(
                    pendiente.PersonaId, pendiente.WorkDate, cancellationToken);
                reprocesados++;
            }
            catch (Exception ex)
            {
                // Un dia que falla no debe abortar los demas: cada resumen es
                // independiente. Pero se cuenta y se loguea, porque un fallo silencioso
                // aca significa horas extra sin pagar.
                fallidos++;
                _logger.LogError(ex,
                    "Backfill de overtime: fallo el recalculo de {PersonaId} en {WorkDate}",
                    typeof(UpdateTenantFeaturesCommandHandler), pendiente.PersonaId, pendiente.WorkDate);
            }
        }

        sideEffects.Add(
            $"Se reprocesaron {reprocesados} resumen(es) diario(s) que estaban esperando " +
            $"aprobacion, desde {desde:yyyy-MM-dd}.");

        if (fallidos > 0)
        {
            sideEffects.Add(
                $"ATENCION: {fallidos} resumen(es) no se pudieron reprocesar. Revisar el log " +
                "y volver a disparar el backfill: esas horas extra no se pagaron.");
        }

        return reprocesados;
    }

    /// <summary>
    /// Procesa los logs crudos de dispositivos que quedaron sin convertir.
    ///
    /// Con BiometricDevices apagada, el webhook guarda el crudo y responde OK en lugar de
    /// rechazar: asi el terminal limpia su cola y no reintenta hasta llenar su buffer y
    /// perder las marcas del dia. El costo de esa decision es que alguien tiene que
    /// retomar esos crudos, y ese alguien es este metodo.
    ///
    /// Sin esto el cliente prende la feature y el periodo en que estuvo apagada queda en
    /// blanco en los reportes, aunque el dato este guardado.
    ///
    /// ProcessRawLogAsync ya es idempotente —chequea si el log esta procesado antes de
    /// hacer algo— asi que correr esto de mas no duplica marcas.
    /// </summary>
    private async Task<int> ReprocessPendingDeviceLogsAsync(
        Guid tenantId,
        DateOnly? backfillFrom,
        List<string> sideEffects,
        CancellationToken cancellationToken)
    {
        var desde = (backfillFrom ?? DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-90)))
            .ToDateTime(TimeOnly.MinValue);

        var pendientes = await _context.DeviceRawLogs
            .AsNoTracking()
            .Where(l => l.TenantId == tenantId
                        && !l.Processed
                        && l.ProcessedAt == null
                        && l.ReceivedAt >= desde)
            .OrderBy(l => l.ReceivedAt)
            .Select(l => l.DeviceRawLogId)
            .ToListAsync(cancellationToken);

        if (pendientes.Count == 0)
        {
            return 0;
        }

        var procesados = 0;
        var fallidos = 0;

        // En orden de llegada: las marcas de un mismo dia tienen que convertirse en el
        // orden en que ocurrieron, o la entrada y la salida pueden quedar invertidas.
        foreach (var id in pendientes)
        {
            try
            {
                await _deviceProcessor.ProcessRawLogAsync(id, cancellationToken);
                procesados++;
            }
            catch (Exception ex)
            {
                fallidos++;
                _logger.LogError(ex,
                    "Backfill de dispositivos: fallo el procesamiento del log {LogId}",
                    typeof(UpdateTenantFeaturesCommandHandler), id);
            }
        }

        sideEffects.Add(
            $"Se procesaron {procesados} log(s) de dispositivos que habian llegado con la " +
            $"feature apagada, desde {desde:yyyy-MM-dd}.");

        if (fallidos > 0)
        {
            sideEffects.Add(
                $"ATENCION: {fallidos} log(s) de dispositivos no se pudieron procesar. " +
                "Revisar el log: esas marcas no entraron al sistema.");
        }

        return procesados;
    }

    private async Task EnsureSuperAdminAsync(CancellationToken cancellationToken)
    {
        var personaId = _currentUser.PersonaId;
        if (string.IsNullOrEmpty(personaId) || !Guid.TryParse(personaId, out var personaGuid))
        {
            throw new UnauthorizedAccessException("Usuario no autenticado");
        }

        if (!await _permissions.HasRoleAsync(personaGuid, "SUPER_ADMIN"))
        {
            throw new UnauthorizedAccessException(
                "Solo un SUPER_ADMIN puede cambiar los feature flags de una empresa");
        }
    }
}
