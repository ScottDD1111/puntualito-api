using CleanArchitecture.Application.Common.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Infrastructure.Services.DeviceAttendance;

public class DirtySummaryProcessor : IDirtySummaryProcessor
{
    private readonly IApplicationDbContext _db;
    private readonly IDailyAttendanceService _dailyAttendanceService;
    private readonly IAppLogger _logger;

    public DirtySummaryProcessor(
        IApplicationDbContext db,
        IDailyAttendanceService dailyAttendanceService,
        IAppLogger logger)
    {
        _db = db;
        _dailyAttendanceService = dailyAttendanceService;
        _logger = logger;
    }

    public async Task ProcessDirtySummariesAsync(Guid tenantId, CancellationToken ct = default)
    {
        // ACOTADO POR EMPRESA. Antes esto era un ToListAsync() pelado sobre toda la tabla, y lo
        // llaman los dos webhooks ANONIMOS de los relojes biometricos: un fichaje en la empresa A
        // recalculaba los resumenes de la B y despues le borraba la cola.
        //
        // DirtySummary no tiene TenantId —solo PersonaId, WorkDate y CreatedAt— asi que la
        // empresa se resuelve por la persona. Se hace con un join y no agregandole la columna
        // porque eso seria una migracion para un dato que ya se puede derivar.
        var pendientes = await _db.DirtySummaries
            .Join(_db.Personas.Where(p => p.TenantId == tenantId),
                  ds => ds.PersonaId,
                  p => p.PersonaId,
                  (ds, p) => ds)
            .ToListAsync(ct);

        if (pendientes.Count == 0)
        {
            _logger.LogInformation(
                "No hay resumenes pendientes para el tenant {TenantId}",
                typeof(DirtySummaryProcessor), tenantId);
            return;
        }

        // Agrupar por persona+dia: la cola puede tener la misma combinacion varias veces y
        // recalcular dos veces lo mismo es trabajo al vacio.
        var grupos = pendientes
            .GroupBy(ds => new { ds.PersonaId, ds.WorkDate })
            .ToList();

        var procesados = 0;
        var conError = 0;

        // SOLO SE BORRA LO QUE SALIO BIEN. Antes el RemoveRange era sobre la lista COMPLETA,
        // incluidos los que habian fallado en el try/catch de abajo: un recalculo que fallaba
        // perdia su marcador y ese dia no volvia a recalcularse nunca. El pendiente existe
        // justamente para poder reintentar.
        var aBorrar = new List<Domain.Entities.DirtySummary>();

        foreach (var grupo in grupos)
        {
            try
            {
                await _dailyAttendanceService.RecalculateSummaryAsync(
                    grupo.Key.PersonaId, grupo.Key.WorkDate, ct);

                procesados++;
                aBorrar.AddRange(grupo);
            }
            catch (Exception ex)
            {
                conError++;
                _logger.LogError(
                    ex,
                    "Error recalculando el resumen de PersonaId={PersonaId}, WorkDate={WorkDate}; queda pendiente para reintentar",
                    typeof(DirtySummaryProcessor),
                    grupo.Key.PersonaId, grupo.Key.WorkDate);
            }
        }

        if (aBorrar.Count > 0)
        {
            _db.DirtySummaries.RemoveRange(aBorrar);
            await _db.SaveChangesAsync(ct);
        }

        _logger.LogInformation(
            "Tenant {TenantId}: {Procesados} resumenes recalculados, {ConError} con error (siguen pendientes)",
            typeof(DirtySummaryProcessor),
            tenantId, procesados, conError);
    }
}
