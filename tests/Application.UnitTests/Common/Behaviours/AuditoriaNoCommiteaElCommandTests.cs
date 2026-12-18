using FluentAssertions;
using NUnit.Framework;

namespace CleanArchitecture.Application.UnitTests.Common.Behaviours;

/// <summary>
/// La auditoria NO puede compartir DbContext con el command.
///
/// EL BUG: AuditLogService guardaba con el MISMO IApplicationDbContext scoped que usa el handler,
/// y AuditLoggingBehaviour lo llama desde un finally, o sea TAMBIEN cuando el handler tiro una
/// excepcion. Si el handler alcanzo a modificar entidades antes de fallar, esas entidades seguian
/// trackeadas en el ChangeTracker, y ese SaveChanges las commiteaba igual: un command que FALLO
/// terminaba persistiendo cambios parciales.
///
/// POR QUE SE LEE EL CODIGO FUENTE y no se arma el escenario: reproducir esto necesita un
/// DbContext de verdad con su ChangeTracker. El helper CreateMockDbSet del proyecto devuelve un
/// Mock&lt;DbSet&gt; sin ChangeTracker, asi que un test con mocks pasaria SIEMPRE, con el bug y sin el
/// —exactamente la falsa sensacion de cobertura que ya nos costo cara con las violaciones de
/// indice unico—. Lo que se fija aca es la decision de diseno que lo hace imposible: que el
/// servicio no tenga manera de tocar el contexto del request.
/// </summary>
[TestFixture]
public class AuditoriaNoCommiteaElCommandTests
{
    private static string RutaDelServicioDeAuditoria =>
        Path.Combine(
            TestContext.CurrentContext.TestDirectory,
            "..", "..", "..", "..", "..",
            "src", "Infrastructure", "Services", "AuditLogService.cs");

    [Test]
    public void ElServicioDeAuditoriaNoRecibeElContextoDelRequest()
    {
        var fuente = CodigoSinComentarios(RutaDelServicioDeAuditoria);

        fuente.Should().NotContain("IApplicationDbContext",
            "mientras el servicio pueda tocar el contexto del command, alguien lo va a volver a " +
            "usar y un command fallido va a volver a persistir cambios parciales");

        fuente.Should().Contain("IServiceScopeFactory",
            "la auditoria se escribe en su propio contexto, en una transaccion aparte");
    }

    [Test]
    public void LosDosMetodosGuardanPorElMismoCamino()
    {
        // LogAsync y LogManualAsync tenian el guardado duplicado. Arreglar uno solo dejaba el bug
        // vivo por la otra puerta.
        var fuente = CodigoSinComentarios(RutaDelServicioDeAuditoria);

        CuantasVeces(fuente, "await GuardarAsync(auditLog);").Should().Be(2,
            "los dos metodos que persisten auditoria tienen que pasar por el mismo lugar");
        CuantasVeces(fuente, "SaveChangesAsync").Should().Be(1,
            "un unico SaveChanges, el del contexto propio");
    }

    [Test]
    public void LaAuditoriaNoSePierdeSiElRequestFueCancelado()
    {
        // Corre en un finally: el token del request puede venir YA cancelado (el cliente corto, o
        // el handler fallo justo por cancelacion). Pasarselo haria perder la auditoria en el
        // camino de error, que son las filas que mas importan.
        var fuente = CodigoSinComentarios(RutaDelServicioDeAuditoria);

        fuente.Should().Contain("SaveChangesAsync(CancellationToken.None)",
            "el guardado de auditoria no puede depender del token del request");
    }

    /// <summary>
    /// Lee el archivo SIN los comentarios.
    ///
    /// Si no, el test se vuelve una trampa: el comentario que explica el bug nombra justamente lo
    /// que la prueba prohibe, y el test falla por su propia documentacion. Ya nos paso con
    /// "ACTIVATION_CODE". Lo que se afirma es sobre el codigo, no sobre la prosa.
    /// </summary>
    private static string CodigoSinComentarios(string ruta)
    {
        var lineas = File.ReadAllLines(ruta)
            .Where(l => !l.TrimStart().StartsWith("//", StringComparison.Ordinal));

        return string.Join(Environment.NewLine, lineas);
    }

    private static int CuantasVeces(string texto, string aguja)
    {
        var n = 0;
        var i = texto.IndexOf(aguja, StringComparison.Ordinal);
        while (i >= 0)
        {
            n++;
            i = texto.IndexOf(aguja, i + aguja.Length, StringComparison.Ordinal);
        }
        return n;
    }
}
