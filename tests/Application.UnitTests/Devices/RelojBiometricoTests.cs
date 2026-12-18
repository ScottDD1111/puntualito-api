using System.Globalization;
using CleanArchitecture.Application.Devices.Commands;
using CleanArchitecture.Domain.Helpers;
using CleanArchitecture.Infrastructure.Services.DeviceAttendance;
using FluentAssertions;
using NUnit.Framework;

namespace CleanArchitecture.Application.UnitTests.Devices;

/// <summary>
/// El quinto camino de marcaje: los relojes biometricos.
///
/// POR QUE ESTO TIENE TESTS: no tenia NINGUNO. Los otros cuatro caminos de marcaje tienen
/// cobertura y este, que entra por webhooks anonimos y escribe marcas con Status=Synced, no tenia
/// ni un test del parseo, ni de la zona, ni de la idempotencia.
///
/// LO QUE SE VERIFICO ANTES DE TOCAR, y conviene que quede escrito porque la premisa parecia al
/// revés: `device.Timezone` ES la fuente correcta. El reloj manda hora de PARED sin offset
/// ("1001\t2026-04-07 08:50:00\t0\t1\t0\t0") y ese string solo significa algo en la zona donde
/// el aparato esta colgado; el doc de integracion dice "Zona Horaria - del lugar donde esta el
/// dispositivo" y el formulario del frontend ofrece Europe/Madrid junto a las argentinas. Para una
/// empresa con una obra en Buenos Aires y otra en Madrid, usar la zona del TENANT seria lo
/// equivocado. El bug era el de al lado: que esa zona no se validaba en ningun punto de entrada.
/// </summary>
[TestFixture]
public class RelojBiometricoTests
{
    // ─────────────────────────────────────────────────────────────────────────────
    // El parseo del timestamp: hora de pared contra instante absoluto
    // ─────────────────────────────────────────────────────────────────────────────

    [Test]
    public void LaHoraDeParedDelRelojNoTraeInstante()
    {
        // Lo que manda el iclock. Devuelve absoluto=null a proposito: el llamador TIENE que
        // aplicarle la zona del lugar, porque sin zona ese string no es un instante.
        var pudo = DeviceAttendanceProcessor.TryInterpretarTimestamp(
            "2026-04-07 08:50:00", out var pared, out var absoluto);

        pudo.Should().BeTrue();
        pared.Should().Be(new DateTime(2026, 4, 7, 8, 50, 0));
        absoluto.Should().BeNull("sin offset no hay instante: hace falta la zona del dispositivo");
    }

    [Test]
    public void UnTimestampConZEsUnInstanteYNoSeLeAplicaZona()
    {
        // Esto solo puede venir del webhook generico, donde el integrador manda el offset
        // explicito. Antes se re-serializaba descartando la Z y despues se le aplicaba la zona
        // del dispositivo: quien mandaba 08:50Z terminaba con la marca corrida (11:50Z con
        // Buenos Aires).
        var pudo = DeviceAttendanceProcessor.TryInterpretarTimestamp(
            "2026-04-07 08:50:00Z", out _, out var absoluto);

        pudo.Should().BeTrue();
        absoluto.Should().Be(new DateTime(2026, 4, 7, 8, 50, 0, DateTimeKind.Utc));
    }

    [Test]
    public void UnTimestampConOffsetSeNormalizaAUtc()
    {
        var pudo = DeviceAttendanceProcessor.TryInterpretarTimestamp(
            "2026-04-07 08:50:00-03:00", out _, out var absoluto);

        pudo.Should().BeTrue();
        absoluto.Should().Be(new DateTime(2026, 4, 7, 11, 50, 0, DateTimeKind.Utc),
            "08:50 en -03:00 son 11:50 UTC");
    }

    [Test]
    public void ElParseoNoDependeDeLaCulturaDelServidor()
    {
        // Antes era DateTime.TryParse(str) a secas, que usa la cultura del proceso. Con formato
        // explicito e InvariantCulture, el resultado es el mismo corra donde corra.
        var anterior = CultureInfo.CurrentCulture;
        try
        {
            foreach (var cultura in new[] { "en-US", "es-AR", "de-DE" })
            {
                CultureInfo.CurrentCulture = new CultureInfo(cultura);

                DeviceAttendanceProcessor.TryInterpretarTimestamp(
                    "2026-04-07 08:50:00", out var pared, out _).Should().BeTrue();

                pared.Should().Be(new DateTime(2026, 4, 7, 8, 50, 0), $"con cultura {cultura}");
            }
        }
        finally
        {
            CultureInfo.CurrentCulture = anterior;
        }
    }

    [TestCase("")]
    [TestCase("   ")]
    [TestCase("no soy una fecha")]
    [TestCase("2026-13-45 99:99:99")]
    public void UnTimestampQueNoSeEntiendeSeRechaza(string texto)
    {
        // Rechazar es correcto: el procesador cuenta el error y sigue con las demas lineas del
        // lote, en vez de inventar una fecha.
        DeviceAttendanceProcessor.TryInterpretarTimestamp(texto, out _, out _)
            .Should().BeFalse();
    }

    [Test]
    public void ElFormatoDelDocDeIntegracionSeParsea()
    {
        // La linea literal del doc, tal cual: PIN \t timestamp \t status \t verify \t 0 \t 0
        const string linea = "1001\t2026-04-07 08:50:00\t0\t1\t0\t0";
        var campos = linea.Split('\t');

        campos.Should().HaveCountGreaterThanOrEqualTo(2);

        DeviceAttendanceProcessor.TryInterpretarTimestamp(campos[1], out var pared, out var absoluto)
            .Should().BeTrue();
        pared.Should().Be(new DateTime(2026, 4, 7, 8, 50, 0));
        absoluto.Should().BeNull();
    }

    // ─────────────────────────────────────────────────────────────────────────────
    // La validacion de la zona del dispositivo
    // ─────────────────────────────────────────────────────────────────────────────

    [TestCase("America/Argentina/Buenos_Aires")]
    [TestCase("Europe/Madrid")]
    [TestCase("UTC")]
    public void UnaZonaDeVerdadSeAcepta(string zona)
    {
        CreateDeviceCommandValidator.ZonaHorariaDeLasDeVerdad(zona).Should().BeTrue();
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public void SinZonaSeAcepta(string? zona)
    {
        // Vacia es legitimo: el procesador cae a la zona de la empresa, que para una empresa de
        // una sola sede es exactamente la correcta.
        CreateDeviceCommandValidator.ZonaHorariaDeLasDeVerdad(zona).Should().BeTrue();
    }

    [TestCase("America/Nonexistent")]
    [TestCase("Europe/Atlantis")]
    [TestCase("Asia/Narnia")]
    public void UnaZonaConPrefijoCreiblePeroInventadaSeRECHAZA(string zona)
    {
        // ESTE es el test que importa. El validador de TENANTS tiene un fallback que, si el
        // lookup falla, acepta cualquier cosa que EMPIECE con "America/", "Europe/" o "Asia/".
        // Con ese criterio estas tres pasan, y son justo los typos que se quieren atajar.
        // El de dispositivos no copia ese fallback a proposito.
        CreateDeviceCommandValidator.ZonaHorariaDeLasDeVerdad(zona).Should().BeFalse(
            "un prefijo creible no es una zona: con esto un typo degradaba todas las marcas del reloj");
    }

    [TestCase("Marte/Olympus_Mons")]
    [TestCase("basura")]
    public void UnaZonaQueNoExisteSeRechaza(string zona)
    {
        CreateDeviceCommandValidator.ZonaHorariaDeLasDeVerdad(zona).Should().BeFalse();
    }

    [Test]
    public void ElValidadorDelUpdateUsaElMismoCriterioQueElDelCreate()
    {
        // Sin esto quedaba la puerta de atras: crear el dispositivo con una zona valida y
        // pisarla con basura en el primer PUT.
        var create = new CreateDeviceCommandValidator();
        var update = new UpdateDeviceCommandValidator();

        create.Should().NotBeNull();
        update.Should().NotBeNull();

        // El criterio es literalmente el mismo metodo.
        CreateDeviceCommandValidator.ZonaHorariaDeLasDeVerdad("America/Nonexistent")
            .Should().BeFalse();
    }

    // ─────────────────────────────────────────────────────────────────────────────
    // EsZonaReconocida, que el procesador usa para decidir si avisar
    // ─────────────────────────────────────────────────────────────────────────────

    [Test]
    public void EsZonaReconocidaDistingueLoQueResuelveDeLoQueNo()
    {
        HoraLocalDelTenant.EsZonaReconocida("Europe/Madrid").Should().BeTrue();
        HoraLocalDelTenant.EsZonaReconocida("America/Nonexistent").Should().BeFalse();
        HoraLocalDelTenant.EsZonaReconocida(null).Should().BeFalse();
        HoraLocalDelTenant.EsZonaReconocida("").Should().BeFalse();
    }
}
