using System.Security.Cryptography;
using System.Text;
using CleanArchitecture.Application.Common.Seguridad;
using FluentAssertions;
using NUnit.Framework;

namespace CleanArchitecture.Application.UnitTests.Common.Seguridad;

/// <summary>
/// El hash del PIN del lado del servidor.
///
/// POR QUE ESTO TIENE TESTS: el movil hashea el PIN contra el deviceId antes de mandarlo, y el
/// servidor guardaba ESE valor tal cual y lo comparaba tal cual. O sea que el valor de la
/// columna era la credencial: copiarlo de la base y mandarlo a /api/personas/login-pin alcanzaba
/// para entrar, sin saber el PIN. Hashear en el cliente no evita eso, solo cambia que string hay
/// que robar.
///
/// Y como el servidor guardaba lo que le llegara, un cliente que no fuera el movil podia mandar
/// el PIN en claro y quedaba en claro. (Asi se descubrio: con un curl en una prueba end-to-end.)
/// </summary>
[TestFixture]
public class HashDePinTests
{
    // Lo que manda el movil: sha256(pin + deviceId). Aca se simula igual.
    private static string LoQueMandaElMovil(string pin, string deviceId)
    {
        using var sha = SHA256.Create();
        return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(pin + deviceId)));
    }

    [Test]
    public void LoGuardadoNoEsLoQueLlego()
    {
        var recibido = LoQueMandaElMovil("322222", "CEL-31208745");

        var guardado = HashDePin.Proteger(recibido);

        guardado.Should().NotBe(recibido,
            "si se guarda el valor del cliente tal cual, ese valor ES la credencial");
    }

    /// <summary>
    /// EL TEST QUE IMPORTA. Tomar el valor de la columna y mandarlo como si fuera el PIN no
    /// tiene que funcionar. Es el pass-the-hash que hacia que leer la base alcanzara para entrar.
    /// </summary>
    [Test]
    public void LoGuardadoNoSirveParaLoguearse()
    {
        var recibido = LoQueMandaElMovil("322222", "CEL-31208745");
        var guardado = HashDePin.Proteger(recibido);

        HashDePin.Verificar(guardado, guardado).Should().BeFalse(
            "quien lea la base no puede replicar la fila para entrar");
    }

    [Test]
    public void ElPinCorrectoEntra()
    {
        var recibido = LoQueMandaElMovil("322222", "CEL-31208745");
        var guardado = HashDePin.Proteger(recibido);

        HashDePin.Verificar(guardado, recibido).Should().BeTrue();
    }

    [Test]
    public void UnPinDistintoNoEntra()
    {
        var guardado = HashDePin.Proteger(LoQueMandaElMovil("322222", "CEL-31208745"));

        HashDePin.Verificar(guardado, LoQueMandaElMovil("322223", "CEL-31208745"))
            .Should().BeFalse();
    }

    /// <summary>
    /// El mismo PIN en el mismo telefono, dos personas distintas: los valores guardados tienen
    /// que ser distintos. Si no, la columna delata quien comparte PIN y una sola rotura sirve
    /// para todos.
    /// </summary>
    [Test]
    public void DosPersonasConElMismoPinGuardanValoresDistintos()
    {
        var recibido = LoQueMandaElMovil("322222", "CEL-31208745");

        HashDePin.Proteger(recibido).Should().NotBe(HashDePin.Proteger(recibido),
            "cada persona lleva su propia sal");
    }

    /// <summary>
    /// El formato viejo —el hash del cliente crudo, sin sal del servidor— se rechaza a proposito:
    /// aceptarlo seria seguir aceptando un valor replicable. Se puede hacer porque no hay
    /// clientes en produccion.
    /// </summary>
    [Test]
    public void ElFormatoViejoSeRechazaYSeDetecta()
    {
        var formatoViejo = LoQueMandaElMovil("322222", "CEL-31208745");

        HashDePin.EsFormatoViejo(formatoViejo).Should().BeTrue();
        HashDePin.Verificar(formatoViejo, formatoViejo).Should().BeFalse();

        HashDePin.EsFormatoViejo(HashDePin.Proteger(formatoViejo)).Should().BeFalse();
    }

    [Test]
    [TestCase(null)]
    [TestCase("")]
    [TestCase(":")]
    [TestCase("salsinhash:")]
    public void UnValorGuardadoRotoNoDejaEntrarANadie(string? guardado)
    {
        HashDePin.Verificar(guardado, "cualquier-cosa").Should().BeFalse();
    }
}
