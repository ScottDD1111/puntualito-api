using CleanArchitecture.Infrastructure.Services;
using FluentAssertions;
using Microsoft.Extensions.Configuration;
using NUnit.Framework;

namespace CleanArchitecture.Application.UnitTests.Common.Seguridad;

/// <summary>
/// La firma de las URLs de fotos.
///
/// POR QUE ESTO TIENE TESTS: /api/photos servia la foto de la cara de cualquier persona del
/// sistema SIN TOKEN y sin chequeo de empresa. No se podia arreglar pidiendo el header
/// Authorization porque el frontend las carga con &lt;img src&gt; en seis componentes y un &lt;img&gt; no
/// manda headers. La autorizacion pasa a viajar en la URL, firmada — y una firma que se puede
/// forjar, o que no vence, no sirve de nada.
/// </summary>
[TestFixture]
public class FirmaDeFotosTests
{
    private const string Secreto = "una-clave-de-prueba-suficientemente-larga-para-hmac-256";
    private const string Foto = "tenant-abc/personas/44444444.jpg";

    private static FirmaDeFotos Crear(string secreto = Secreto) =>
        new(new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Jwt:SecretKey"] = secreto })
            .Build());

    /// <summary>Saca el exp y el sig de la URL firmada, como haria el endpoint.</summary>
    private static (string path, long exp, string sig) Partir(string firmada)
    {
        var partes = firmada.Split('?');
        var qs = partes[1].Split('&')
            .Select(x => x.Split('=', 2))
            .ToDictionary(x => x[0], x => x[1]);

        return (partes[0], long.Parse(qs["exp"]), qs["sig"]);
    }

    [Test]
    public void LaFirmaQueGenera_Verifica()
    {
        var firma = Crear();

        var (path, exp, sig) = Partir(firma.Firmar(Foto)!);

        firma.EsValida(path, exp, sig).Should().BeTrue();
    }

    /// <summary>
    /// EL TEST QUE IMPORTA. Sin firma no se sirve nada: ese era exactamente el estado anterior,
    /// cualquiera con un path se llevaba la foto.
    /// </summary>
    [Test]
    public void SinFirma_NoVale()
    {
        Crear().EsValida(Foto, DateTimeOffset.UtcNow.AddMinutes(30).ToUnixTimeSeconds(), "")
            .Should().BeFalse();
    }

    [Test]
    public void UnaFirmaInventada_NoVale()
    {
        Crear().EsValida(Foto, DateTimeOffset.UtcNow.AddMinutes(30).ToUnixTimeSeconds(), "AAAAAAAAAAAAAAAA")
            .Should().BeFalse();
    }

    /// <summary>
    /// La firma vale para ESA foto. Si no, con una sola URL legitima se leerian todas las demas
    /// cambiando el path.
    /// </summary>
    [Test]
    public void LaFirmaDeUnaFotoNoSirveParaOtra()
    {
        var firma = Crear();
        var (_, exp, sig) = Partir(firma.Firmar(Foto)!);

        firma.EsValida("tenant-xyz/personas/99999999.jpg", exp, sig).Should().BeFalse();
    }

    /// <summary>
    /// Y vale hasta SU vencimiento. Estirar el exp tiene que invalidarla: si no, el vencimiento
    /// seria un adorno que el que llama elige.
    /// </summary>
    [Test]
    public void EstirarElVencimiento_InvalidaLaFirma()
    {
        var firma = Crear();
        var (path, exp, sig) = Partir(firma.Firmar(Foto)!);

        firma.EsValida(path, exp + 86_400, sig).Should().BeFalse();
    }

    [Test]
    public void UnaFirmaVencida_NoVale()
    {
        var firma = Crear();
        var ayer = DateTimeOffset.UtcNow.AddDays(-1).ToUnixTimeSeconds();

        // Se arma una valida para ayer: la firma es correcta, lo que falla es la fecha.
        var (path, _, _) = Partir(firma.Firmar(Foto)!);
        var sigDeAyer = Partir(firma.Firmar(Foto)!).sig;

        firma.EsValida(path, ayer, sigDeAyer).Should().BeFalse();
    }

    /// <summary>
    /// Con otra clave, otra firma. Rotar el secreto del JWT tiene que invalidar las URLs viejas.
    /// </summary>
    [Test]
    public void ConOtraClave_LaFirmaNoVale()
    {
        var (path, exp, sig) = Partir(Crear().Firmar(Foto)!);

        Crear("otra-clave-distinta-igual-de-larga-para-el-hmac-256").EsValida(path, exp, sig)
            .Should().BeFalse();
    }

    [Test]
    public void SinClaveConfigurada_NoArranca()
    {
        var act = () => new FirmaDeFotos(new ConfigurationBuilder().Build());

        act.Should().Throw<InvalidOperationException>(
            "un fallback silencioso a una clave fija convierte la firma en decoración");
    }

    [Test]
    [TestCase(null)]
    [TestCase("")]
    public void SinFoto_DevuelveLoMismo(string? path)
    {
        Crear().Firmar(path).Should().Be(path);
    }

    /// <summary>Una URL absoluta la sirve otro: no hay nada que firmar.</summary>
    [Test]
    public void UnaUrlAbsolutaNoSeToca()
    {
        const string externa = "https://cdn.ejemplo.com/foto.jpg";

        Crear().Firmar(externa).Should().Be(externa);
    }
}
