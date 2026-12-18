using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Domain.Enums;
using CleanArchitecture.Web.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Web.Endpoints;

public class WebhookIclock : EndpointGroupBase
{
    public override void Map(WebApplication app)
    {
        var group = app.MapGroup("/api/webhook/iclock")
            .WithGroupName("WebhookIclock")
            .WithTags("WebhookIclock")
            .AllowAnonymous();

        group.MapGet("/cdata", Handshake).WithName("IclockHandshake");
        group.MapPost("/cdata", ReceiveAttendancePush).WithName("IclockReceiveAttendancePush");
    }

    public static async Task<IResult> Handshake(
        IApplicationDbContext db,
        IAppLogger logger,
        [AsParameters] IclockHandshakeParams query)
    {
        if (string.IsNullOrWhiteSpace(query.SN))
        {
            return Results.BadRequest("SN is required");
        }

        var device = await db.Devices
            .FirstOrDefaultAsync(d => d.PhysicalDeviceId == query.SN && d.IsActive);

        if (device is null)
        {
            logger.LogWarning("ICLOCK handshake: device not found SN={SN}", typeof(WebhookIclock), query.SN);
            return Results.NotFound();
        }

        device.LastSeen = DateTime.UtcNow;
        await db.SaveChangesAsync();

        var response =
            $"GET OPTION FROM: {query.SN}\r\n" +
            "Stamp=9999\r\n" +
            "OpStamp=9999\r\n" +
            "PhotoStamp=9999\r\n" +
            "ErrorDelay=60\r\n" +
            "Delay=30\r\n" +
            "TransTimes=00:00;14:05\r\n" +
            "TransInterval=1\r\n" +
            "TransFlag=TransData AttLog\tOpLog\r\n" +
            "Realtime=1\r\n" +
            "Encrypt=0";

        return Results.Text(response, "text/plain");
    }

    public static async Task<IResult> ReceiveAttendancePush(
        HttpRequest request,
        IApplicationDbContext db,
        IAppLogger logger,
        IDeviceAttendanceProcessor processor,
        IDirtySummaryProcessor dirtyProcessor,
        IFeatureFlagService featureFlags,
        [AsParameters] IclockPushParams query)
    {
        if (string.IsNullOrWhiteSpace(query.SN))
        {
            return Results.BadRequest("SN is required");
        }

        var device = await db.Devices
            .FirstOrDefaultAsync(d => d.PhysicalDeviceId == query.SN && d.IsActive);

        if (device is null)
        {
            logger.LogWarning("ICLOCK push: device not found SN={SN}", typeof(WebhookIclock), query.SN);
            return Results.NotFound();
        }

        // Validate API key — always required
        if (string.IsNullOrEmpty(device.ApiKey))
        {
            logger.LogWarning("ICLOCK push: device {SN} has no API key configured, rejecting", typeof(WebhookIclock), query.SN);
            return Results.Json(new { error = "Device has no API key configured. Generate one in the admin panel." }, statusCode: 403);
        }

        if (string.IsNullOrEmpty(query.key) || query.key != device.ApiKey)
        {
            logger.LogWarning("ICLOCK push: invalid API key for SN={SN}", typeof(WebhookIclock), query.SN);
            return Results.Unauthorized();
        }

        // Read raw body
        using var reader = new StreamReader(request.Body);
        var rawBody = await reader.ReadToEndAsync();

        var lines = rawBody.Split('\n', StringSplitOptions.RemoveEmptyEntries);

        // Save raw log
        var rawLog = new Domain.Entities.DeviceRawLog
        {
            DeviceRawLogId = Guid.NewGuid(),
            DeviceSerialNumber = query.SN,
            DeviceId = device.DeviceId,
            TenantId = device.TenantId,
            TableType = query.table ?? "UNKNOWN",
            RawBody = rawBody,
            RecordCount = lines.Length,
            ReceivedAt = DateTime.UtcNow,
            ClockSkewSeconds = device.ClockSkewSeconds
        };

        db.DeviceRawLogs.Add(rawLog);

        // Update device timestamps
        device.LastSeen = DateTime.UtcNow;
        device.LastSyncAt = DateTime.UtcNow;

        await db.SaveChangesAsync();

        // Gate de BiometricDevices. Va DESPUES de persistir el DeviceRawLog y ANTES de
        // convertirlo en Attendance.
        //
        // Si la feature esta apagada se responde "OK" igual, que es lo que el protocolo
        // ICLOCK espera para que el terminal limpie su cola. Devolver un error lo haria
        // reintentar hasta llenar el buffer y perder las marcas del dia. El crudo queda
        // guardado sin procesar, y ProcessRawLogAsync (que es idempotente) lo puede
        // retomar por id cuando la feature se vuelva a prender.
        if (!await featureFlags.IsEnabledAsync(device.TenantId, TenantFeature.BiometricDevices))
        {
            logger.LogWarning(
                "ICLOCK: BiometricDevices apagada para el tenant {TenantId}. " +
                "Se guardo DeviceRawLogId={LogId} SIN procesar.",
                typeof(WebhookIclock), device.TenantId, rawLog.DeviceRawLogId);

            return Results.Text("OK", "text/plain");
        }

        // Process ATTLOG synchronously (Hangfire disabled on free tier)
        if (string.Equals(query.table, "ATTLOG", StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                await processor.ProcessRawLogAsync(rawLog.DeviceRawLogId);
                await dirtyProcessor.ProcessDirtySummariesAsync(device.TenantId);

                logger.LogInformation(
                    "ICLOCK: processed DeviceRawLogId={LogId}, SN={SN}, records={Count}",
                    typeof(WebhookIclock),
                    rawLog.DeviceRawLogId, query.SN, lines.Length);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "ICLOCK: error processing log {LogId}",
                    typeof(WebhookIclock), rawLog.DeviceRawLogId);
            }
        }

        return Results.Text("OK", "text/plain");
    }
}

// Query parameter models
public class IclockHandshakeParams
{
    public string? SN { get; set; }
    public string? options { get; set; }
    public string? language { get; set; }
    public string? pushver { get; set; }
}

public class IclockPushParams
{
    public string? SN { get; set; }
    public string? table { get; set; }
    public string? Stamp { get; set; }
    public string? key { get; set; }
}
