using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Enums;
using CleanArchitecture.Domain.Helpers;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Infrastructure.Services.DeviceAttendance;

public class DeviceAttendanceProcessor : IDeviceAttendanceProcessor
{
    private readonly IApplicationDbContext _db;
    private readonly IAppLogger _logger;

    public DeviceAttendanceProcessor(IApplicationDbContext db, IAppLogger logger)
    {
        _db = db;
        _logger = logger;
    }

    public async Task ProcessRawLogAsync(Guid deviceRawLogId, CancellationToken ct = default)
    {
        var rawLog = await _db.DeviceRawLogs
            .FirstOrDefaultAsync(r => r.DeviceRawLogId == deviceRawLogId, ct);

        if (rawLog is null)
        {
            _logger.LogWarning("DeviceRawLog not found: {Id}", typeof(DeviceAttendanceProcessor), deviceRawLogId);
            return;
        }

        if (rawLog.Processed)
        {
            _logger.LogInformation("DeviceRawLog already processed: {Id}", typeof(DeviceAttendanceProcessor), deviceRawLogId);
            return;
        }

        var device = await _db.Devices
            .FirstOrDefaultAsync(d => d.PhysicalDeviceId == rawLog.DeviceSerialNumber && d.IsActive, ct);

        if (device is null)
        {
            rawLog.Processed = true;
            rawLog.ProcessedAt = DateTime.UtcNow;
            rawLog.ErrorCount = 1;
            rawLog.ErrorDetails = $"Device not found for SN={rawLog.DeviceSerialNumber}";
            await _db.SaveChangesAsync(ct);
            return;
        }

// LA ZONA DEL DISPOSITIVO ES LA FUENTE CORRECTA, y no es obvio, asi que queda escrito:
        // el reloj manda hora de PARED sin offset ("1001\t2026-04-07 08:50:00\t0\t1\t0\t0") y ese
        // string solo significa algo en la zona donde el aparato esta colgado. El doc de
        // integracion lo dice igual: "Zona Horaria - del lugar donde esta el dispositivo". Para
        // una empresa con una obra en Buenos Aires y otra en Madrid, usar la zona del TENANT
        // seria lo equivocado.
        //
        // PERO EL RESPALDO NO PUEDE SER UTC. Y aca este camino es distinto de los otros cuatro:
        // en /mark el fallback a UTC degrada la CLASIFICACION —el timestamp guardado sigue
        // siendo el UTC correcto que mando el movil, y arreglar la zona despues recalcula bien—
        // mientras que aca degrada EL DATO: el 08:30 del reloj se guarda como 08:30Z, tres horas
        // corrido, con Status=Synced y RequiresApproval=false, o sea como marca buena. Arreglar
        // la zona despues no recupera nada.
        //
        // Asi que el respaldo es la zona del TENANT, que para una empresa de una sola sede es
        // exactamente la correcta, y solo si esa tampoco sirve se cae a UTC.
        var zonaDelDispositivo = device.Timezone;

        // La del tenant se carga SIEMPRE, no solo como respaldo: ademas de cubrir al
        // dispositivo sin zona, es la que decide a que DIA se imputa cada marca (ver abajo).
        var zonaDelTenantParaElDia = await _db.Tenants
            .Where(t => t.TenantId == device.TenantId)
            .Select(t => t.Timezone)
            .FirstOrDefaultAsync(ct);

        var zonaUsada = zonaDelDispositivo;

        if (string.IsNullOrWhiteSpace(zonaDelDispositivo)
            || !TimeZoneInfo.TryFindSystemTimeZoneById(zonaDelDispositivo, out _))
        {
            zonaUsada = zonaDelTenantParaElDia;

            _logger.LogWarning(
                "Device SN={SN} no tiene zona horaria valida ('{ZonaDispositivo}'); se usa la de la empresa ('{ZonaTenant}')",
                typeof(DeviceAttendanceProcessor),
                rawLog.DeviceSerialNumber,
                zonaDelDispositivo ?? "(vacía)",
                zonaDelTenantParaElDia ?? "(vacía)");
        }

        var lines = rawLog.RawBody.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        var processedCount = 0;
        var errorCount = 0;
        var duplicateCount = 0;

        // LOS HASHES DE ESTE LOTE, que la consulta a la base no puede ver.
        //
        // La guarda de abajo pregunta a la BASE, pero los Attendance que este loop va agregando
        // viven en el change tracker hasta el SaveChangesAsync del final. EF Core no los
        // persiste antes de una consulta, asi que dos lineas IDENTICAS en el mismo POST pasaban
        // las dos la guarda y se insertaban las dos. Un reloj que manda el mismo lote duplicado
        // dentro de un unico request metia todo dos veces.
        var hashesDeEsteLote = new HashSet<string>(StringComparer.Ordinal);
        var errorDetails = new List<string>();

        foreach (var line in lines)
        {
            try
            {
                var trimmedLine = line.Trim();
                if (string.IsNullOrWhiteSpace(trimmedLine))
                    continue;

                var fields = trimmedLine.Split('\t');
                if (fields.Length < 4)
                {
                    errorCount++;
                    errorDetails.Add($"Invalid format (fields={fields.Length}): {Truncate(trimmedLine, 100)}");
                    continue;
                }

                var pin = fields[0].Trim();
                var timestampStr = fields[1].Trim();
                var statusStr = fields[2].Trim();
                var verifyStr = fields[3].Trim();

                // Hash de idempotencia, para que un reloj que reenvia un lote no duplique.
                //
                // LA CONSULTA VA ACOTADA POR EMPRESA, y eso es lo que arregla una fuga: el hash
                // se calcula sobre la linea cruda ("PIN\ttimestamp\tstatus\tverify"), que NO
                // incluye el numero de serie del reloj. Asi que el PIN 1001 fichando a las 08:50
                // en la empresa A da el MISMO hash que el PIN 1001 a las 08:50 en la empresa B
                // —que es otra persona— y la consulta no filtraba por tenant: la marca de la
                // segunda empresa se descartaba como "ya procesada". Un fichaje perdido, en otra
                // empresa, sin un solo error.
                //
                // A PROPOSITO NO SE CAMBIA EL HASH para incluir la serie: los hashes ya
                // guardados se calcularon sobre la linea sola, y cambiar la formula los
                // invalidaria a todos. Un reloj que reenviara un lote viejo despues del cambio
                // duplicaria todo. Acotar la consulta arregla la colision real —que es entre
                // empresas— sin tocar un solo dato existente.
                //
                // Dentro de una misma empresa, dos lineas con el mismo PIN y el mismo segundo SI
                // son la misma marca reportada dos veces: una persona no puede fichar en dos
                // lugares en el mismo segundo. Ahi deduplicar es correcto.
                var hash = ComputeSha256(trimmedLine);

                // Primero el lote, que es en memoria, y la base SOLO si hace falta: asi una
                // linea repetida dentro del mismo POST no paga una consulta.
                var repetidaEnElLote = !hashesDeEsteLote.Add(hash);

                var yaProcesada = repetidaEnElLote
                    || await _db.Attendances.AnyAsync(
                           a => a.DeviceLogHash == hash && a.TenantId == device.TenantId, ct);

                if (yaProcesada)
                {
                    // Se cuenta APARTE, no como procesada. Antes hacia processedCount++ y
                    // continue, asi que el lote quedaba con Processed=true y el total de lineas,
                    // y una marca descartada no dejaba ni un rastro. Comparar con /sync, que
                    // devuelve un estado Duplicate explicito.
                    duplicateCount++;
                    continue;
                }

                // Parse timestamp.
                //
                // Formato EXPLICITO y cultura invariante: el protocolo manda
                // "yyyy-MM-dd HH:mm:ss" y antes esto era DateTime.TryParse(str) a secas, que usa
                // la cultura del proceso. Hoy no muerde porque ese formato es inequivoco en
                // cualquier cultura, pero el dia que entre un firmware que mande "dd/MM/yyyy" el
                // mismo string parsea distinto segun donde corra el server.
                //
                // DOS CASOS, y antes se trataban igual:
                //   - hora de PARED sin offset: es lo que manda el reloj iclock, y hay que
                //     interpretarla con la zona del lugar.
                //   - instante ABSOLUTO con offset o Z: solo puede venir del webhook generico,
                //     donde el integrador lo manda explicito. Aplicarle una zona encima lo
                //     corre; ya es absoluto y hay que respetarlo.
                if (!TryInterpretarTimestamp(timestampStr, out var localTimestamp, out var instanteAbsoluto))
                {
                    errorCount++;
                    errorDetails.Add($"Invalid timestamp: {timestampStr}");
                    continue;
                }

                // Find persona by EmployeeNumber within same tenant
                var persona = await _db.Personas
                    .FirstOrDefaultAsync(p =>
                        p.EmployeeNumber == pin &&
                        p.TenantId == device.TenantId &&
                        p.IsActive, ct);

                if (persona is null)
                {
                    // Create unmatched log
                    var unmatched = new UnmatchedDeviceLog
                    {
                        UnmatchedDeviceLogId = Guid.NewGuid(),
                        DeviceSerialNumber = rawLog.DeviceSerialNumber,
                        DeviceId = device.DeviceId,
                        TenantId = device.TenantId,
                        Pin = pin,
                        DeviceTimestamp = localTimestamp,
                        RawLine = trimmedLine,
                        Reason = "PIN_NOT_FOUND",
                        CreatedAt = DateTime.UtcNow
                    };
                    _db.UnmatchedDeviceLogs.Add(unmatched);
                    errorCount++;
                    errorDetails.Add($"PIN not found: {pin}");
                    continue;
                }

                // Map status: 0=CheckIn, 1=CheckOut
                var attendanceType = int.TryParse(statusStr, out var statusInt) && statusInt == 1
                    ? AttendanceType.CheckOut
                    : AttendanceType.CheckIn;

                // Map verify method: 1=Fingerprint, 2=Card, 3=Code, 4=Face
                var authMethod = MapVerifyMethod(verifyStr);

                // Por el helper, no con ConvertTimeToUtc a pelo: esta es la direccion que
                // LANZA cuando la hora local no existe (la que se saltea al adelantar el reloj
                // en primavera), y una marca perdida por eso seria absurda. Ver AUtc.
                // Si el integrador ya mando el instante, se respeta y no se le aplica zona.
                var utcTimestamp = instanteAbsoluto
                    ?? HoraLocalDelTenant.AUtc(localTimestamp, zonaUsada, out _);

                var zonaValida = instanteAbsoluto is not null
                    || HoraLocalDelTenant.EsZonaReconocida(zonaUsada);

                if (!zonaValida)
                {
                    // Ni la del dispositivo ni la de la empresa sirven. La hora de pared se
                    // guarda como si fuera UTC, o sea corrida por el offset del lugar. Se
                    // registra como error del lote ademas del log: es un dato que entra mal y
                    // alguien tiene que poder encontrarlo despues.
                    errorDetails.Add(
                        $"Zona horaria sin resolver (dispositivo='{zonaDelDispositivo ?? "(vacía)"}', "
                        + $"empresa='{zonaDelTenantParaElDia ?? "(vacía)"}'): {timestampStr} se guarda como UTC");
                }

                // SIN GRUPO NO SE PUEDE IMPUTAR LA MARCA, y antes se intentaba igual con
                // Guid.Empty. Attendance.GroupId es Guid NO nullable con una FK onDelete
                // Restrict, y no existe ningun Group con GroupId vacio, asi que ese insert
                // violaba la foreign key.
                //
                // Y lo grave es el RADIO: el SaveChangesAsync es UNICO, al final del lote y
                // FUERA del try/catch por linea. Asi que una sola persona sin grupo se llevaba
                // las otras doscientas lineas del lote, y ademas se perdian las
                // actualizaciones del rawLog (Processed, ErrorDetails) porque viajaban en el
                // mismo SaveChanges — el lote quedaba sin procesar y el reloj lo reintentaba
                // para siempre.
                //
                // Se trata como lo que es: una marca que no se puede atribuir. Mismo mecanismo
                // que PIN_NOT_FOUND, que ya existia para esto.
                if (persona.GroupId is null && device.GroupId is null)
                {
                    _db.UnmatchedDeviceLogs.Add(new UnmatchedDeviceLog
                    {
                        UnmatchedDeviceLogId = Guid.NewGuid(),
                        DeviceSerialNumber = rawLog.DeviceSerialNumber,
                        DeviceId = device.DeviceId,
                        TenantId = device.TenantId,
                        Pin = pin,
                        DeviceTimestamp = localTimestamp,
                        RawLine = trimmedLine,
                        Reason = "GROUP_NOT_FOUND",
                        CreatedAt = DateTime.UtcNow
                    });
                    errorCount++;
                    errorDetails.Add(
                        $"Sin grupo: ni la persona (PIN {pin}) ni el dispositivo tienen grupo asignado");
                    continue;
                }

                var groupId = persona.GroupId ?? device.GroupId!.Value;

                var attendance = new Attendance
                {
                    AttendanceId = Guid.NewGuid(),
                    ClientGeneratedId = Guid.NewGuid(),
                    TenantId = device.TenantId,
                    PersonaId = persona.PersonaId,
                    GroupId = groupId,
                    PhysicalDeviceId = rawLog.DeviceSerialNumber,
                    ModeId = 1,
                    AttendanceType = attendanceType,
                    Timestamp = utcTimestamp,
                    DeviceLocalTime = localTimestamp,
                    DeviceLogHash = hash,
                    Status = AttendanceStatus.Synced,
                    GeoLat = device.GeoLat ?? 0,
                    GeoLng = device.GeoLng ?? 0,
                    GeoAccuracy = 0,
                    AuthenticationMethod = authMethod,
                    BiometricPassed = null,
                    // El reloj biometrico verifica en el dispositivo y manda un fichaje, no una
                    // confianza. El 1.0 y el 0.8 que habia aca eran constantes escritas a mano.
                    BiometricConfidence = null,
                    BiometricThresholdUsed = null,
                    IsGeoValid = true,
                    GeoRadiusUsed = 0,
                    GeoDistanceMeters = 0,
                    RequiresApproval = false,
                    Archived = false,
                    Created = DateTimeOffset.UtcNow,
                    CreatedBy = "device-sync"
                };

                _db.Attendances.Add(attendance);

                // EL workDate SALE DEL CALENDARIO DEL TENANT, no del dispositivo.
                //
                // Son dos cosas distintas y antes se mezclaban: la zona del DISPOSITIVO
                // interpreta el INSTANTE (arriba), pero el DIA al que se imputa ese instante lo
                // decide el calendario de quien paga las horas. Antes este workDate salia de
                // localTimestamp —hora del dispositivo— y despues DailyAttendanceService armaba
                // la ventana de ese dia con la zona del TENANT. Dos calendarios: con una obra en
                // Madrid y la sede en Buenos Aires, las marcas de los bordes del dia caian en un
                // dia y su resumen en otro. Es el mismo criterio que usa /mark, que calcula el
                // workDate sobre la hora local del tenant.
                var horaLocalDelTenant = HoraLocalDelTenant.Convertir(utcTimestamp, zonaDelTenantParaElDia, out _);
                var workDate = DateOnly.FromDateTime(horaLocalDelTenant);

                // LOS TURNOS QUE CRUZAN MEDIANOCHE: una salida a las 02:00 pertenece al turno
                // que arranco el dia ANTERIOR. Los cuatro caminos de la app corrigen la fecha
                // con ShiftTimeHelper.DetermineWorkDate, pero para eso hay que resolver el turno
                // de la persona, y este procesador deliberadamente no lo hace: solo deja el dia
                // marcado como sucio y DailyAttendanceService —que si resuelve turnos— recalcula.
                //
                // Asi que en vez de duplicar la resolucion de turno aca, con una marca de
                // madrugada se marcan sucios LOS DOS dias. El recalculo es idempotente, asi que
                // marcar uno de mas no cuesta nada; no marcarlo deja el resumen del turno
                // nocturno sin recalcular, que es una salida que nunca se cuenta.
                var diasSucios = new List<DateOnly> { workDate };

                if (horaLocalDelTenant.Hour < 12)
                {
                    diasSucios.Add(workDate.AddDays(-1));
                }

                foreach (var dia in diasSucios)
                {
                    var yaEstaba = await _db.DirtySummaries
                        .AnyAsync(ds => ds.PersonaId == persona.PersonaId && ds.WorkDate == dia, ct);

                    if (!yaEstaba)
                    {
                        _db.DirtySummaries.Add(new DirtySummary
                        {
                            DirtySummaryId = Guid.NewGuid(),
                            PersonaId = persona.PersonaId,
                            WorkDate = dia,
                            CreatedAt = DateTime.UtcNow
                        });
                    }
                }

                processedCount++;
            }
            catch (Exception ex)
            {
                errorCount++;
                errorDetails.Add($"Exception: {ex.Message}");
                _logger.LogError(ex, "Error processing line in DeviceRawLog {Id}", typeof(DeviceAttendanceProcessor), deviceRawLogId);
            }
        }

        // Los duplicados se dejan ASENTADOS, no solo contados: una linea descartada tiene que
        // poder encontrarse despues. Van en ErrorDetails porque DeviceRawLog no tiene una
        // columna propia para esto y agregarsela seria una migracion; el texto deja claro que
        // no es un error del lote.
        if (duplicateCount > 0)
        {
            errorDetails.Insert(0,
                $"{duplicateCount} linea(s) descartadas por hash repetido dentro de la empresa "
                + "(ya estaban procesadas)");
        }

        // Update raw log status
        rawLog.Processed = true;
        rawLog.ProcessedAt = DateTime.UtcNow;
        rawLog.ProcessedCount = processedCount;
        rawLog.ErrorCount = errorCount;
        rawLog.ErrorDetails = errorDetails.Count > 0
            ? string.Join(" | ", errorDetails.Take(50)) // Limit error details size
            : null;

        await _db.SaveChangesAsync(ct);

        _logger.LogInformation(
            "Processed DeviceRawLog {Id}: {Processed} processed, {Duplicates} duplicates, {Errors} errors",
            typeof(DeviceAttendanceProcessor),
            deviceRawLogId, processedCount, duplicateCount, errorCount);
    }

    private static AuthenticationMethod MapVerifyMethod(string verifyStr)
    {
        if (!int.TryParse(verifyStr, out var verify))
            return AuthenticationMethod.Fingerprint;

        return verify switch
        {
            1 => AuthenticationMethod.Fingerprint,
            2 => AuthenticationMethod.Card,
            3 => AuthenticationMethod.Code,
            4 => AuthenticationMethod.Face,
            _ => AuthenticationMethod.Fingerprint
        };
    }

    private static string ComputeSha256(string input)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(input));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    private static string Truncate(string value, int maxLength)
    {
        return value.Length <= maxLength ? value : value[..maxLength] + "...";
    }
    /// <summary>
    /// Interpreta el timestamp de una linea del reloj. Metodo PURO, para poder testearlo: este
    /// camino de marcaje no tenia ni un test y esta es su decision mas delicada.
    ///
    /// DISTINGUE DOS COSAS QUE ANTES SE TRATABAN IGUAL:
    ///
    ///   "2026-04-07 08:50:00"        hora de PARED. Es lo que manda el reloj iclock, sin
    ///                                offset, y solo significa algo con la zona del lugar.
    ///                                Devuelve <paramref name="absoluto"/> en null: el llamador
    ///                                tiene que aplicarle la zona.
    ///
    ///   "2026-04-07 08:50:00Z"       INSTANTE absoluto. Solo puede venir del webhook generico,
    ///   "2026-04-07 08:50:00-03:00"  donde el integrador lo manda explicito. Aplicarle una zona
    ///                                encima lo correria: ya esta resuelto.
    ///
    /// Con formato EXPLICITO y cultura invariante. Antes era DateTime.TryParse(str) a secas, que
    /// usa la cultura del proceso: con "yyyy-MM-dd HH:mm:ss" es inequivoco, pero el dia que
    /// entre un firmware que mande "dd/MM/yyyy" el mismo string parsea distinto segun el server.
    /// </summary>
    public static bool TryInterpretarTimestamp(
        string texto,
        out DateTime horaDePared,
        out DateTime? absoluto)
    {
        horaDePared = default;
        absoluto = null;

        if (string.IsNullOrWhiteSpace(texto)) return false;

        var formatosDePared = new[] { "yyyy-MM-dd HH:mm:ss", "yyyy-MM-ddTHH:mm:ss", "yyyy-MM-dd HH:mm" };

        if (DateTime.TryParseExact(
                texto.Trim(), formatosDePared, CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var pared))
        {
            horaDePared = pared;
            return true;
        }

        if (DateTimeOffset.TryParse(
                texto.Trim(), CultureInfo.InvariantCulture, DateTimeStyles.None, out var conOffset))
        {
            absoluto = conOffset.UtcDateTime;
            horaDePared = conOffset.DateTime;
            return true;
        }

        return false;
    }
}
