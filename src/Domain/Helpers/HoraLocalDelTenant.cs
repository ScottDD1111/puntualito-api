namespace CleanArchitecture.Domain.Helpers;

/// <summary>
/// Pasa el timestamp UTC de una marca a la hora local de la empresa.
///
/// POR QUE EXISTE: los turnos se definen en hora LOCAL ("de 08:00 a 17:00") y las marcas se
/// guardan en UTC. Comparar una contra la otra sin convertir corre todo por el desfasaje de la
/// zona, y el error no se ve: la marca entra igual, solo queda mal clasificada.
///
/// Fue exactamente lo que paso. Los tres caminos de marcaje —/mark, /mark/supervisor y el
/// /sync del movil— hacian `TimeOnly.FromDateTime(timestamp)` sobre el UTC crudo y lo
/// comparaban contra las horas del turno con 120 minutos de tolerancia. Para una empresa en
/// UTC-3 con turno 08:00-17:00 la ventana aceptada quedaba 03:00-16:00 local, asi que las
/// entradas pasaban de casualidad y TODAS las salidas normales caian afuera, iban a aprobacion
/// manual y el resumen diario las leia como "sin salida": nadie acumulaba horas.
///
/// Lo mismo valia para la fecha. Una marca del viernes a las 22:00 local es sabado 01:00 en
/// UTC, asi que la busqueda del turno miraba el dia equivocado de la semana.
///
/// Es la regla del proyecto (ver CLAUDE.md, "Timestamps — SIEMPRE UTC") aplicada donde faltaba:
/// se guarda en UTC, y la conversion a hora local del tenant se hace dentro del calculo.
/// </summary>
public static class HoraLocalDelTenant
{
    /// <summary>
    /// Devuelve el instante expresado en la hora local de la empresa.
    ///
    /// Si la zona esta vacia o no se reconoce cae a UTC y avisa con <paramref name="zonaValida"/>
    /// en false, para que el llamador lo registre. Deliberadamente NO lanza: una marca no puede
    /// fallar porque la empresa tenga mal escrita la zona horaria. Peor clasificada, pero
    /// registrada.
    /// </summary>
    public static DateTime Convertir(DateTime timestampUtc, string? timezone, out bool zonaValida)
    {
        TimeZoneInfo zona;

        if (!string.IsNullOrWhiteSpace(timezone)
            && TimeZoneInfo.TryFindSystemTimeZoneById(timezone, out var encontrada))
        {
            zona = encontrada;
            zonaValida = true;
        }
        else
        {
            zona = TimeZoneInfo.Utc;
            zonaValida = false;
        }

        return TimeZoneInfo.ConvertTimeFromUtc(
            DateTime.SpecifyKind(timestampUtc, DateTimeKind.Utc), zona);
    }

    /// <summary>
    /// El camino INVERSO: una hora local de la empresa expresada en UTC.
    ///
    /// POR QUE HACE FALTA: los turnos y las ventanas de dias se razonan en hora local ("el
    /// miercoles de 00:00 a 23:59") pero las marcas se guardan en UTC, asi que para traer las
    /// marcas de un dia hay que traducir los bordes de la ventana al UTC que les corresponde.
    /// Sin esto, el calculo de horas acumuladas se arma su propia conversion, que es como
    /// aparecieron las cinco de DailyAttendanceService.
    ///
    /// MISMO CONTRATO QUE Convertir: si la zona no se reconoce cae a UTC y avisa por
    /// <paramref name="zonaValida"/>. No lanza.
    ///
    /// Y ADEMAS cubre un caso que esta direccion tiene y la otra no: una hora local que NO
    /// EXISTE. En el salto de primavera el reloj se adelanta y una hora entera desaparece; si el
    /// borde de la ventana cae justo ahi, `ConvertTimeToUtc` lanza ArgumentException. Para una
    /// ventana de consulta eso seria absurdo —no puede haber marcas en una hora que no existio—
    /// asi que se resuelve con el offset de la zona en vez de reventar. No es teorico: hubo
    /// paises que hacian el cambio de hora exactamente a medianoche, que es justo donde caen
    /// estos bordes.
    /// </summary>
    public static DateTime AUtc(DateTime horaLocal, string? timezone, out bool zonaValida)
    {
        TimeZoneInfo zona;

        if (!string.IsNullOrWhiteSpace(timezone)
            && TimeZoneInfo.TryFindSystemTimeZoneById(timezone, out var encontrada))
        {
            zona = encontrada;
            zonaValida = true;
        }
        else
        {
            zona = TimeZoneInfo.Utc;
            zonaValida = false;
        }

        // Unspecified a proposito: ConvertTimeToUtc rechaza un DateTime que ya diga ser UTC o
        // local de la maquina. Lo que tenemos es "hora de pared de la empresa", que no es
        // ninguna de las dos.
        var sinZona = DateTime.SpecifyKind(horaLocal, DateTimeKind.Unspecified);

        if (zona.IsInvalidTime(sinZona))
        {
            // La hora no existe en esa zona. GetUtcOffset si devuelve un offset utilizable,
            // asi que se usa ese en vez de dejar que ConvertTimeToUtc lance.
            return DateTime.SpecifyKind(sinZona - zona.GetUtcOffset(sinZona), DateTimeKind.Utc);
        }

        // Si la hora es AMBIGUA (salto de otono, ocurre dos veces) ConvertTimeToUtc elige la
        // interpretacion de horario estandar. Es deterministico y no lanza: alcanza para un
        // borde de ventana, donde una hora de diferencia no cambia que marcas entran.
        return TimeZoneInfo.ConvertTimeToUtc(sinZona, zona);
    }

    /// <summary>
    /// Si una zona se reconoce, sin convertir nada.
    ///
    /// Existe para los llamadores que necesitan SABER si la zona sirve aunque no vayan a
    /// convertir con ella —el procesador de relojes, que a veces recibe el instante ya absoluto
    /// del integrador y en ese caso no aplica ninguna zona pero igual tiene que decidir si
    /// avisar. La alternativa era que cada uno llamara a TryFindSystemTimeZoneById por su
    /// cuenta, que es como el procesador termino con su propia resolucion de zona duplicada.
    /// </summary>
    public static bool EsZonaReconocida(string? timezone) =>
        !string.IsNullOrWhiteSpace(timezone)
        && TimeZoneInfo.TryFindSystemTimeZoneById(timezone, out _);
}
