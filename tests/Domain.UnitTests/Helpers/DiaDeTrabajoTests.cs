using CleanArchitecture.Domain.Enums;
using CleanArchitecture.Domain.Helpers;
using FluentAssertions;
using NUnit.Framework;

namespace CleanArchitecture.Domain.UnitTests.Helpers;

/// <summary>
/// La traduccion del dia de la semana de .NET al del dominio.
///
/// POR QUE ESTO TIENE TESTS: son dos numeraciones que coinciden en seis de siete valores.
/// `(WorkDayOfWeek)(int)fecha.DayOfWeek` anda de lunes a sabado y el domingo devuelve 0, que
/// no es un valor valido del enum ni puede existir en la base (la columna guarda 1..7).
///
/// Y no falla ruidosamente: la consulta simplemente no matchea, el turno "no existe", y el
/// empleado ve "Sin turno asignado para Domingo". Una marca legitima termina clasificada como
/// fuera de horario un dia a la semana, y el resto de la semana todo parece correcto. Un test
/// escrito un martes pasa igual.
///
/// Estaba mal en los dos caminos del /sync y en la validacion de WorkSchedules, y estaba bien
/// —copiado a mano— en otros cuatro lugares. Estos tests son para que la unica version que
/// queda no se rompa, y para que el domingo no vuelva a ser un caso especial que alguien
/// olvida.
/// </summary>
[TestFixture]
public class DiaDeTrabajoTests
{
    [Test]
    public void ElDomingoEsSieteYNoCero()
    {
        // EL caso del bug. .NET dice 0; la columna guarda 7.
        DiaDeTrabajo.De(DayOfWeek.Sunday).Should().Be(WorkDayOfWeek.Sunday);
        ((int)DiaDeTrabajo.De(DayOfWeek.Sunday)).Should().Be(7);
    }

    [TestCase(DayOfWeek.Monday, WorkDayOfWeek.Monday)]
    [TestCase(DayOfWeek.Tuesday, WorkDayOfWeek.Tuesday)]
    [TestCase(DayOfWeek.Wednesday, WorkDayOfWeek.Wednesday)]
    [TestCase(DayOfWeek.Thursday, WorkDayOfWeek.Thursday)]
    [TestCase(DayOfWeek.Friday, WorkDayOfWeek.Friday)]
    [TestCase(DayOfWeek.Saturday, WorkDayOfWeek.Saturday)]
    [TestCase(DayOfWeek.Sunday, WorkDayOfWeek.Sunday)]
    public void TraduceLosSieteDias(DayOfWeek deNet, WorkDayOfWeek delDominio)
    {
        DiaDeTrabajo.De(deNet).Should().Be(delDominio);
    }

    [Test]
    public void NuncaDevuelveUnValorFueraDelEnum()
    {
        // La propiedad que de verdad importa: pase lo que pase, el resultado tiene que ser
        // un valor que pueda existir en la columna. Un 0 no puede.
        foreach (var dia in Enum.GetValues<DayOfWeek>())
        {
            var resultado = DiaDeTrabajo.De(dia);

            ((int)resultado).Should().BeInRange(1, 7,
                $"el {dia} dio {(int)resultado}, y la columna solo guarda 1..7");
            Enum.IsDefined(resultado).Should().BeTrue(
                $"el {dia} dio un valor que no existe en WorkDayOfWeek");
        }
    }

    [Test]
    public void LosSieteDiasDanSieteValoresDistintos()
    {
        // Si dos dias colapsaran en el mismo valor, el turno de uno se aplicaria al otro.
        var traducidos = Enum.GetValues<DayOfWeek>()
            .Select(DiaDeTrabajo.De)
            .ToList();

        traducidos.Should().OnlyHaveUniqueItems();
        traducidos.Should().HaveCount(7);
    }

    [Test]
    public void DateOnlyYDateTimeDanLoMismoQueElDayOfWeek()
    {
        // Las tres sobrecargas tienen que coincidir, porque los call sites usan las tres:
        // el /sync pasa un DateOnly, la validacion de WorkSchedules un DateTime.
        // 2026-10-11 fue domingo, justamente el dia roto.
        var domingo = new DateOnly(2026, 10, 11);
        domingo.DayOfWeek.Should().Be(DayOfWeek.Sunday, "si no, el test no prueba lo que cree");

        DiaDeTrabajo.De(domingo).Should().Be(WorkDayOfWeek.Sunday);
        DiaDeTrabajo.De(domingo.ToDateTime(new TimeOnly(23, 59))).Should().Be(WorkDayOfWeek.Sunday);
        DiaDeTrabajo.De(domingo.ToDateTime(TimeOnly.MinValue)).Should().Be(WorkDayOfWeek.Sunday);
    }

    [Test]
    public void LaHoraNoCambiaElDia()
    {
        // Un turno nocturno de domingo sigue siendo domingo a las 23:59.
        var domingo = new DateOnly(2026, 10, 11);

        foreach (var hora in new[] { 0, 1, 6, 12, 18, 23 })
        {
            DiaDeTrabajo.De(domingo.ToDateTime(new TimeOnly(hora, 30)))
                .Should().Be(WorkDayOfWeek.Sunday, $"a las {hora}:30 del domingo");
        }
    }

    [Test]
    public void UnaSemanaCompletaDeFechasRealesSeTraduceEnOrden()
    {
        // Del lunes 2026-10-05 al domingo 2026-10-11.
        var esperados = new[]
        {
            WorkDayOfWeek.Monday, WorkDayOfWeek.Tuesday, WorkDayOfWeek.Wednesday,
            WorkDayOfWeek.Thursday, WorkDayOfWeek.Friday, WorkDayOfWeek.Saturday,
            WorkDayOfWeek.Sunday
        };

        var lunes = new DateOnly(2026, 10, 5);
        lunes.DayOfWeek.Should().Be(DayOfWeek.Monday);

        for (var i = 0; i < 7; i++)
        {
            DiaDeTrabajo.De(lunes.AddDays(i)).Should().Be(esperados[i],
                $"el dia {i} contado desde el lunes");
        }
    }
}
