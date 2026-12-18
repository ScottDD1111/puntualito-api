using CleanArchitecture.Application.Common.Planillas;
using FluentAssertions;
using NUnit.Framework;

namespace CleanArchitecture.Application.UnitTests.Planillas;

/// <summary>
/// La columna Turno: que grupo se lleva que turno, y que filas no entran.
///
/// Spec: docs/02-modulos.md, modulo 2.
///
/// POR QUE ESTO TIENE TESTS: antes de la columna Turno, la planilla creaba personas y
/// grupos pero ninguna asignacion de horario. El summary nacia con
/// IsScheduledToWork=false y el modulo de Reportes mostraba CERO aunque la gente hubiera
/// fichado — medido con una empresa real: 06:00 a 14:00 marcadas, Dashboard diciendo "8h
/// puntual", y el consolidado en 0 registros.
///
/// La regla vive en un solo lugar porque el preview y la confirmacion tienen que decir lo
/// mismo. Si el preview acepta una fila que la confirmacion despues omite, el cliente ve
/// "47 correctas" y termina con 44 personas sin entender por que.
/// </summary>
[TestFixture]
public class TurnosDeLaPlanillaTests
{
    private static readonly Guid Manana = Guid.Parse("aaaaaaaa-0000-0000-0000-000000000001");
    private static readonly Guid Tarde = Guid.Parse("aaaaaaaa-0000-0000-0000-000000000002");

    private static Dictionary<string, Guid> TurnosDeLaEmpresa() => new()
    {
        ["MANANA"] = Manana,
        ["TARDE"] = Tarde,
    };

    private static FilaDePlanilla Fila(int nro, string grupo, string turno) => new()
    {
        NumeroDeFila = nro,
        Documento = $"3000000{nro}",
        Nombre = "Pedro",
        Apellido = "Gomez",
        Grupo = grupo,
        Turno = turno,
    };

    [Test]
    public void CadaGrupoSeLlevaElTurnoDeSusFilas()
    {
        var r = TurnosDeLaPlanilla.Resolver(
            new[]
            {
                Fila(2, "Produccion", "MANANA"),
                Fila(3, "Produccion", "MANANA"),
                Fila(4, "Mostrador", "TARDE"),
            },
            TurnosDeLaEmpresa());

        r.Problemas.Should().BeEmpty();
        r.FilasOmitidas.Should().BeEmpty();
        r.TurnoPorGrupo.Should().HaveCount(2);
        r.TurnoPorGrupo["Produccion"].Should().Be(Manana);
        r.TurnoPorGrupo["Mostrador"].Should().Be(Tarde);
    }

    [Test]
    public void UnTurnoQueNoExiste_OmiteLaFilaYDiceCualesSonLosValidos()
    {
        var r = TurnosDeLaPlanilla.Resolver(
            new[] { Fila(2, "Produccion", "ROTATIVO") },
            TurnosDeLaEmpresa());

        r.FilasOmitidas.Should().BeEquivalentTo(new[] { 2 });
        r.TurnoPorGrupo.Should().BeEmpty();

        var problema = r.Problemas.Should().ContainSingle().Subject;
        problema.NumeroDeFila.Should().Be(2);
        problema.Problema.Should().Contain("ROTATIVO");
        // Decirle cuales SI valen es la diferencia entre corregir la planilla y adivinar.
        problema.Detalle.Should().Contain("MANANA").And.Contain("TARDE");
    }

    [Test]
    public void UnGrupoConDosTurnosDistintos_SenalaLaOtraFila()
    {
        var r = TurnosDeLaPlanilla.Resolver(
            new[]
            {
                Fila(2, "Produccion", "MANANA"),
                Fila(7, "Produccion", "TARDE"),
            },
            TurnosDeLaEmpresa());

        // La primera entra; la que contradice es la que se omite.
        r.FilasOmitidas.Should().BeEquivalentTo(new[] { 7 });
        r.TurnoPorGrupo["Produccion"].Should().Be(Manana);

        var problema = r.Problemas.Should().ContainSingle().Subject;
        problema.NumeroDeFila.Should().Be(7);
        problema.Detalle.Should().Contain("fila 2",
            "sin el numero de la otra fila hay que buscarla a mano en una planilla de 100");

        // Un mostrador con turno manana y turno tarde es un caso REAL, no un error de
        // tipeo. El mensaje tiene que decir que hacer, no solo que algo no cuadra.
        problema.Detalle.Should().Contain("dos grupos")
            .And.Contain("Produccion MANANA")
            .And.Contain("Produccion TARDE");
    }

    [Test]
    public void ElTurnoNoDistingueMayusculas_PeroElGrupoTampoco()
    {
        var r = TurnosDeLaPlanilla.Resolver(
            new[]
            {
                Fila(2, "Produccion", "MANANA"),
                Fila(3, "PRODUCCION", "MANANA"),
            },
            TurnosDeLaEmpresa());

        r.Problemas.Should().BeEmpty("es el mismo grupo y el mismo turno escrito distinto");
        r.TurnoPorGrupo.Should().HaveCount(1);
    }

    [Test]
    public void SinNingunTurnoEnLaEmpresa_LoDiceEnVezDeListarNada()
    {
        var r = TurnosDeLaPlanilla.Resolver(
            new[] { Fila(2, "Produccion", "MANANA") },
            new Dictionary<string, Guid>());

        r.FilasOmitidas.Should().BeEquivalentTo(new[] { 2 });
        r.Problemas.Should().ContainSingle()
            .Which.Detalle.Should().Contain("no tiene ningun turno",
                "listar una lista vacia no le dice nada al que llena la planilla");
    }

    [Test]
    public void LasFilasBuenasDeUnGrupoRotoNoArrastranAlResto()
    {
        var r = TurnosDeLaPlanilla.Resolver(
            new[]
            {
                Fila(2, "Produccion", "MANANA"),
                Fila(3, "Produccion", "TARDE"),      // contradice
                Fila(4, "Mostrador", "TARDE"),       // otro grupo, sano
            },
            TurnosDeLaEmpresa());

        r.FilasOmitidas.Should().BeEquivalentTo(new[] { 3 });
        r.TurnoPorGrupo.Should().HaveCount(2, "Mostrador no tiene por que caerse");
        r.TurnoPorGrupo["Mostrador"].Should().Be(Tarde);
    }
}
