using CleanArchitecture.Domain.Helpers;
using FluentAssertions;
using NUnit.Framework;

namespace CleanArchitecture.Domain.UnitTests.Helpers;

/// <summary>
/// La conversion del timestamp de una marca a la hora local de la empresa.
///
/// POR QUE ESTO TIENE TESTS: los tres caminos de marcaje —/mark, /mark/supervisor y el /sync
/// del movil— comparaban el timestamp UTC crudo contra las horas del turno, que son LOCALES,
/// con 120 minutos de tolerancia. Para una empresa en UTC-3 con turno 08:00-17:00 la ventana
/// aceptada quedaba 03:00-16:00 local: las entradas pasaban de casualidad y TODAS las salidas
/// normales caian afuera, iban a aprobacion manual, y el resumen diario las leia como "sin
/// salida". Resultado: nadie acumulaba horas. En la prueba end-to-end quedaron 10 resumenes y
/// uno solo con horas, y ese porque se aprobo la marca a mano.
///
/// El error no se veia porque la marca entraba igual: solo quedaba mal clasificada.
/// </summary>
[TestFixture]
public class HoraLocalDelTenantTests
{
    private static readonly TimeOnly InicioTurno = new(8, 0);
    private static readonly TimeOnly FinTurno = new(17, 0);
    private const int ToleranciaDelHandler = 120;

    [Test]
    public void ConvierteAlaZonaDeLaEmpresa()
    {
        // 20:10 UTC son 17:10 en Buenos Aires.
        var local = HoraLocalDelTenant.Convertir(
            new DateTime(2026, 10, 8, 20, 10, 0, DateTimeKind.Utc),
            "America/Argentina/Buenos_Aires",
            out var zonaValida);

        zonaValida.Should().BeTrue();
        local.Hour.Should().Be(17);
        local.Minute.Should().Be(10);
    }

    /// <summary>
    /// Una zona al otro lado de Greenwich, para que el test falle si alguien "arregla" esto
    /// restando tres horas fijas en vez de convertir de verdad.
    /// </summary>
    [Test]
    public void TambienConvierteHaciaAdelante()
    {
        var local = HoraLocalDelTenant.Convertir(
            new DateTime(2026, 10, 8, 20, 10, 0, DateTimeKind.Utc),
            "Europe/Madrid",
            out var zonaValida);

        zonaValida.Should().BeTrue();
        local.Hour.Should().Be(22, "Madrid esta adelantado respecto de UTC, no atrasado");
    }

    /// <summary>
    /// Una zona mal escrita no puede tirar abajo una marca: el empleado fue a trabajar.
    /// Cae a UTC, lo avisa, y la marca se registra.
    /// </summary>
    [Test]
    [TestCase("Mars/Olympus_Mons")]
    [TestCase("")]
    [TestCase(null)]
    public void UnaZonaQueNoSeReconoceCaeAutcYAvisa(string? timezone)
    {
        var utc = new DateTime(2026, 10, 8, 20, 10, 0, DateTimeKind.Utc);

        var local = HoraLocalDelTenant.Convertir(utc, timezone, out var zonaValida);

        zonaValida.Should().BeFalse("el llamador tiene que poder registrar que la zona esta mal");
        local.Hour.Should().Be(20, "sin zona valida se queda en UTC, pero no explota");
    }

    /// <summary>
    /// EL CASO QUE ESTABA ROTO. Una salida a las 17:10 locales de una empresa en UTC-3, con
    /// turno 08:00-17:00 y 120 minutos de tolerancia, esta DENTRO de la ventana. Comparando el
    /// UTC crudo (20:10) cae afuera, que es lo que mandaba toda salida a aprobacion manual.
    /// </summary>
    [Test]
    public void UnaSalidaNormalEntraDentroDeLaVentanaDelTurno()
    {
        var utc = new DateTime(2026, 10, 8, 20, 10, 0, DateTimeKind.Utc);

        var local = HoraLocalDelTenant.Convertir(utc, "America/Argentina/Buenos_Aires", out _);

        ShiftTimeHelper.IsTimeWithinShiftWithTolerance(
                TimeOnly.FromDateTime(local), InicioTurno, FinTurno, ToleranciaDelHandler)
            .Should().BeTrue("17:10 es una salida normal de un turno que termina 17:00");

        ShiftTimeHelper.IsTimeWithinShiftWithTolerance(
                TimeOnly.FromDateTime(utc), InicioTurno, FinTurno, ToleranciaDelHandler)
            .Should().BeFalse(
                "esto es el bug: comparar el UTC crudo deja 20:10 fuera de la ventana. " +
                "Si este assert empieza a fallar, se perdio la razon de ser de la conversion");
    }

    /// <summary>
    /// Lo que SI tiene que quedar afuera sigue quedando afuera: la conversion no es un permiso
    /// para cualquier hora. 02:00 locales con un turno de 08:00 a 17:00 esta fuera incluso con
    /// las dos horas de tolerancia.
    /// </summary>
    [Test]
    public void UnaMarcaDeMadrugadaSigueQuedandoFueraDeLaVentana()
    {
        var utc = new DateTime(2026, 10, 9, 5, 0, 0, DateTimeKind.Utc); // 02:00 en Buenos Aires

        var local = HoraLocalDelTenant.Convertir(utc, "America/Argentina/Buenos_Aires", out _);

        TimeOnly.FromDateTime(local).Hour.Should().Be(2);
        ShiftTimeHelper.IsTimeWithinShiftWithTolerance(
                TimeOnly.FromDateTime(local), InicioTurno, FinTurno, ToleranciaDelHandler)
            .Should().BeFalse();
    }

    /// <summary>
    /// El otro medio del mismo bug, que casi se pasa por alto: la FECHA. Una marca del viernes
    /// a las 22:00 locales es sabado 01:00 en UTC. Derivando el dia del UTC, la busqueda del
    /// turno miraba el sabado —donde probablemente no hay turno asignado— y el resumen se
    /// imputaba al dia equivocado.
    /// </summary>
    [Test]
    public void LaFechaYElDiaDeLaSemanaSalenDeLaHoraLocal()
    {
        // Viernes 9 de octubre de 2026, 22:00 en Buenos Aires = sabado 10, 01:00 UTC.
        var utc = new DateTime(2026, 10, 10, 1, 0, 0, DateTimeKind.Utc);

        utc.DayOfWeek.Should().Be(DayOfWeek.Saturday, "en UTC ya es sabado");

        var local = HoraLocalDelTenant.Convertir(utc, "America/Argentina/Buenos_Aires", out _);

        local.DayOfWeek.Should().Be(DayOfWeek.Friday,
            "para la empresa sigue siendo viernes, y el turno del viernes es el que corresponde");
        DateOnly.FromDateTime(local).Should().Be(new DateOnly(2026, 10, 9));
    }

    /// <summary>
    /// Argentina no cambia la hora, pero el producto no es solo para Argentina. Si alguna vez se
    /// reemplaza la conversion por un offset fijo, este test lo encuentra: Madrid esta en +2 en
    /// julio y en +1 en enero.
    /// </summary>
    [Test]
    public void RespetaElHorarioDeVerano()
    {
        var julio = HoraLocalDelTenant.Convertir(
            new DateTime(2026, 7, 15, 12, 0, 0, DateTimeKind.Utc), "Europe/Madrid", out _);
        var enero = HoraLocalDelTenant.Convertir(
            new DateTime(2026, 1, 15, 12, 0, 0, DateTimeKind.Utc), "Europe/Madrid", out _);

        julio.Hour.Should().Be(14);
        enero.Hour.Should().Be(13);
    }
    // ═══════════════════════════════════════════════════════════════════════════════
    // AUtc: el camino inverso, hora local de la empresa -> UTC
    //
    // POR QUE EXISTE: los turnos y las ventanas de dia se razonan en hora local ("el miercoles
    // de 00:00 a 23:59") y las marcas se guardan en UTC, asi que para traer las marcas de un dia
    // hay que traducir los bordes. DailyAttendanceService —de donde salen las horas que la
    // empresa PAGA— tenia su propia version de esta conversion, distinta de la del helper.
    // ═══════════════════════════════════════════════════════════════════════════════

    [Test]
    public void AUtc_UsaElOffsetDeLaEmpresa()
    {
        // Buenos Aires es UTC-3: la medianoche local son las 03:00 UTC.
        var medianocheLocal = new DateTime(2026, 10, 14, 0, 0, 0);

        var utc = HoraLocalDelTenant.AUtc(medianocheLocal, "America/Argentina/Buenos_Aires", out var valida);

        valida.Should().BeTrue();
        utc.Should().Be(new DateTime(2026, 10, 14, 3, 0, 0, DateTimeKind.Utc));
    }

    [Test]
    public void AUtc_YConvertir_SonInversas()
    {
        // La propiedad que de verdad importa: si una redondea distinto que la otra, una marca
        // puede quedar fuera de la ventana de su propio dia.
        const string zona = "America/Argentina/Buenos_Aires";

        foreach (var hora in new[] { 0, 1, 7, 12, 18, 23 })
        {
            var local = new DateTime(2026, 10, 14, hora, 30, 0);

            var utc = HoraLocalDelTenant.AUtc(local, zona, out _);
            var vuelta = HoraLocalDelTenant.Convertir(utc, zona, out _);

            vuelta.Should().Be(local, $"ida y vuelta de las {hora}:30");
        }
    }

    [Test]
    public void AUtc_ConZonaDesconocidaCaeAUtcYAvisa()
    {
        var local = new DateTime(2026, 10, 14, 9, 0, 0);

        var utc = HoraLocalDelTenant.AUtc(local, "No/Existe", out var valida);

        valida.Should().BeFalse("el llamador tiene que poder registrarlo");
        utc.Should().Be(DateTime.SpecifyKind(local, DateTimeKind.Utc),
            "sin zona reconocible se trata como UTC, igual que Convertir");
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public void AUtc_SinZonaCaeAUtcYAvisa(string? zona)
    {
        var local = new DateTime(2026, 10, 14, 9, 0, 0);

        var utc = HoraLocalDelTenant.AUtc(local, zona, out var valida);

        valida.Should().BeFalse();
        utc.Should().Be(DateTime.SpecifyKind(local, DateTimeKind.Utc));
    }

    [Test]
    public void AUtc_NoLanzaConUnaHoraLocalQueNoExiste()
    {
        // EL CASO QUE LA OTRA DIRECCION NO TIENE. En el salto de primavera el reloj se adelanta
        // y una hora entera desaparece. ConvertTimeToUtc LANZA ArgumentException con una hora de
        // esas, y si eso cae en el borde de la ventana de un dia, el calculo del resumen muere.
        // No puede haber marcas en una hora que no existio, asi que reventar seria absurdo.
        var zona = TimeZoneInfo.FindSystemTimeZoneById("America/New_York");
        var enElHueco = new DateTime(2026, 3, 8, 2, 30, 0);

        // Si esta precondicion falla, el test no esta probando lo que cree.
        zona.IsInvalidTime(enElHueco).Should().BeTrue(
            "2026-03-08 02:30 tiene que ser una hora que no existe en New York");

        var acto = () => HoraLocalDelTenant.AUtc(enElHueco, "America/New_York", out _);

        acto.Should().NotThrow();
        acto().Kind.Should().Be(DateTimeKind.Utc);
    }

    [Test]
    public void AUtc_NoLanzaConUnaHoraLocalQueOcurreDosVeces()
    {
        // El salto de otono: el reloj se atrasa y la misma hora local pasa dos veces. No lanza,
        // elige horario estandar. Para un borde de ventana alcanza: una hora de diferencia no
        // cambia que marcas entran en el dia.
        var zona = TimeZoneInfo.FindSystemTimeZoneById("America/New_York");
        var ambigua = new DateTime(2026, 11, 1, 1, 30, 0);

        zona.IsAmbiguousTime(ambigua).Should().BeTrue(
            "2026-11-01 01:30 tiene que ocurrir dos veces en New York");

        var acto = () => HoraLocalDelTenant.AUtc(ambigua, "America/New_York", out _);

        acto.Should().NotThrow();
    }

    [Test]
    public void AUtc_LaVentanaDeUnDiaCompletoDaVeinticuatroHoras()
    {
        // Como lo usa DailyAttendanceService: los dos bordes del dia local.
        const string zona = "America/Argentina/Buenos_Aires";
        var desde = new DateTime(2026, 10, 14, 0, 0, 0);
        var hasta = new DateTime(2026, 10, 14, 23, 59, 59);

        var utcDesde = HoraLocalDelTenant.AUtc(desde, zona, out _);
        var utcHasta = HoraLocalDelTenant.AUtc(hasta, zona, out _);

        (utcHasta - utcDesde).Should().BeCloseTo(TimeSpan.FromHours(24), TimeSpan.FromSeconds(1));
        utcDesde.Should().BeBefore(utcHasta);
    }
}
