using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Domain.Enums;
using CleanArchitecture.Web.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Web.Endpoints;

public class WebhookGeneric : EndpointGroupBase
{
    public override void Map(WebApplication app)
    {
        var group = app.MapGroup("/api/webhook")
            .WithGroupName("WebhookGeneric")
            .WithTags("WebhookGeneric")
            .AllowAnonymous();

        group.MapPost("/attendance", ReceiveGenericAttendance).WithName("GenericReceiveAttendance");
    }

    public static async Task<IResult> ReceiveGenericAttendance(
        IApplicationDbContext db,
        IAppLogger logger,
        IDeviceAttendanceProcessor processor,
        IDirtySummaryProcessor dirtyProcessor,
        IFeatureFlagService featureFlags,
        [FromHeader(Name = "X-Device-Key")] string? deviceKey,
        [FromBody] GenericAttendanceRequest body)
    {
        if (string.IsNullOrWhiteSpace(body.SerialNumber))
        {
            return Results.BadRequest(new GenericAttendanceResponse
            {
                Processed = 0,
                Errors = new List<string> { "serialNumber is required" }
            });
        }

        var device = await db.Devices
            .FirstOrDefaultAsync(d => d.PhysicalDeviceId == body.SerialNumber && d.IsActive);

        if (device is null)
        {
            logger.LogWarning("Generic webhook: device not found SN={SN}", typeof(WebhookGeneric), body.SerialNumber);
            return Results.NotFound(new GenericAttendanceResponse
            {
                Processed = 0,
                Errors = new List<string> { $"Device not found: {body.SerialNumber}" }
            });
        }

        // Validate device key — always required
        if (string.IsNullOrEmpty(device.ApiKey))
        {
            logger.LogWarning("Generic webhook: device {SN} has no API key configured", typeof(WebhookGeneric), body.SerialNumber);
            return Results.Json(new GenericAttendanceResponse
            {
                Processed = 0,
                Errors = new List<string> { "Device has no API key configured" }
            }, statusCode: 403);
        }

        if (string.IsNullOrEmpty(deviceKey) || deviceKey != device.ApiKey)
        {
            logger.LogWarning("Generic webhook: invalid API key for SN={SN}", typeof(WebhookGeneric), body.SerialNumber);
            return Results.Json(new GenericAttendanceResponse
            {
                Processed = 0,
                Errors = new List<string> { "Invalid device key" }
            }, statusCode: 401);
        }

        var errors = new List<string>();
        var records = body.Records ?? new List<GenericAttendanceRecord>();

        if (records.Count == 0)
        {
            return Results.Ok(new GenericAttendanceResponse
            {
                Processed = 0,
                Errors = new List<string> { "No records provided" }
            });
        }

        // Build raw body from records for storage.
        //
        // EL "K" DEL FORMATO NO ES DECORATIVO. Este endpoint recibe JSON, asi que un integrador
        // PUEDE mandar el timestamp con offset explicito ("2026-04-07T08:50:00Z" o con -03:00),
        // que es lo correcto de su parte. Antes se re-serializaba con "yyyy-MM-dd HH:mm:ss", que
        // DESCARTA el offset, y el procesador —que solo recibe el id del rawLog y vuelve a leer
        // este texto— le aplicaba igual la zona del dispositivo. Resultado: quien mandaba 08:50Z
        // terminaba con la marca corrida por el offset del lugar (11:50Z con Buenos Aires).
        //
        // Con "K" el offset sobrevive: vacio si vino sin offset (el caso documentado y comun, que
        // sigue igual), "Z" si vino en UTC, "+hh:mm" si vino con offset. El procesador distingue
        // los dos casos.
        var rawLines = records.Select(r =>
            $"{r.Pin}\t{r.Timestamp:yyyy-MM-dd HH:mm:ssK}\t{r.Type}\t{r.VerifyMethod}\t0\t0");
        var rawBody = string.Join("\n", rawLines);

        var rawLog = new Domain.Entities.DeviceRawLog
        {
            DeviceRawLogId = Guid.NewGuid(),
            DeviceSerialNumber = body.SerialNumber,
            DeviceId = device.DeviceId,
            TenantId = device.TenantId,
            TableType = "ATTLOG",
            RawBody = rawBody,
            RecordCount = records.Count,
            ReceivedAt = DateTime.UtcNow,
            ClockSkewSeconds = device.ClockSkewSeconds
        };

        db.DeviceRawLogs.Add(rawLog);

        // Update device timestamps
        device.LastSeen = DateTime.UtcNow;
        device.LastSyncAt = DateTime.UtcNow;

        await db.SaveChangesAsync();

        // Gate de BiometricDevices. Va DESPUES de persistir el DeviceRawLog y ANTES de
        // convertirlo en Attendance, a proposito.
        //
        // Si la feature esta apagada NO se devuelve un error: el terminal reintentaria
        // hasta llenar su buffer y perderia las marcas del dia. En cambio se responde OK
        // para que limpie su cola, y el crudo queda guardado sin procesar. Cuando la
        // feature se vuelve a prender, ProcessRawLogAsync se puede llamar con esos ids
        // (es idempotente), asi que no se pierde ni una marca.
        if (!await featureFlags.IsEnabledAsync(device.TenantId, TenantFeature.BiometricDevices))
        {
            logger.LogWarning(
                "Generic webhook: BiometricDevices apagada para el tenant {TenantId}. " +
                "Se guardo DeviceRawLogId={LogId} con {Count} registros SIN procesar.",
                typeof(WebhookGeneric), device.TenantId, rawLog.DeviceRawLogId, records.Count);

            return Results.Ok(new GenericAttendanceResponse
            {
                Processed = 0,
                Errors = new List<string>
                {
                    "Device integration is not enabled for this organization. " +
                    "Records were stored and will be processed when it is enabled."
                }
            });
        }

        // Process synchronously (Hangfire disabled on free tier)
        try
        {
            await processor.ProcessRawLogAsync(rawLog.DeviceRawLogId);
            await dirtyProcessor.ProcessDirtySummariesAsync(device.TenantId);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Generic webhook: error processing log {LogId}",
                typeof(WebhookGeneric), rawLog.DeviceRawLogId);
            errors.Add($"Processing error: {ex.Message}");
        }

        logger.LogInformation(
            "Generic webhook: processed DeviceRawLogId={LogId}, SN={SN}, records={Count}",
            typeof(WebhookGeneric),
            rawLog.DeviceRawLogId, body.SerialNumber, records.Count);

        return Results.Ok(new GenericAttendanceResponse
        {
            Processed = records.Count,
            Errors = errors
        });
    }
}

// DTOs for generic webhook
public class GenericAttendanceRequest
{
    public string SerialNumber { get; set; } = string.Empty;
    public List<GenericAttendanceRecord>? Records { get; set; }
}

public class GenericAttendanceRecord
{
    public string Pin { get; set; } = string.Empty;
    public DateTime Timestamp { get; set; }
    public int Type { get; set; } // 0=CheckIn, 1=CheckOut
    public int VerifyMethod { get; set; } // 1=Fingerprint, 2=Card, 3=Code, 4=Face
}

public class GenericAttendanceResponse
{
    public int Processed { get; set; }
    public List<string> Errors { get; set; } = new();
}
