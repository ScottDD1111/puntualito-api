using CleanArchitecture.Domain.Helpers;
using FluentAssertions;
using NUnit.Framework;

namespace CleanArchitecture.Domain.UnitTests.Helpers;

/// <summary>
/// El acotado de las medidas de geolocalizacion.
///
/// POR QUE ESTO TIENE TESTS: en SQL Server un decimal que no entra en la precision declarada no
/// se trunca, tira error 8115 y la operacion falla. GeoDistanceMeters es decimal(8,2) y
/// GeoAccuracy decimal(5,2), asi que son topes bajos: 999.999,99 y 999,99 metros.
///
/// El disparador real no es un empleado de viaje: es una ubicacion de grupo guardada en (0,0),
/// que da unos 7.000.000 de metros desde Argentina. Y el peor lugar donde explota es el /sync,
/// donde el write es un SaveChanges unico para todo el lote: una fila pasada de rango se lleva
/// tambien las marcas buenas, y como el movil reintenta sin tope, ese telefono no vuelve a
/// sincronizar nunca.
///
/// Los casos de borde importan mas que el camino feliz: el tope EXACTO tiene que pasar (si lo
/// acotara de mas, perderiamos un valor que si entra) y un centavo mas tiene que acotarse.
/// </summary>
[TestFixture]
public class GeoAcotadoTests
{
    [Test]
    public void LaDistanciaDeUnaUbicacionEnCeroCeroNoRevienta()
    {
        // ~7.000 km, el caso que motivo todo esto.
        GeoAcotado.Distancia(7_000_000m).Should().Be(GeoAcotado.TopeDistancia);
    }

    [Test]
    public void LaDistanciaNormalPasaIntacta()
    {
        // Lo que de verdad mide el producto: metros, decenas de metros.
        GeoAcotado.Distancia(0m).Should().Be(0m);
        GeoAcotado.Distancia(12.5m).Should().Be(12.5m);
        GeoAcotado.Distancia(250m).Should().Be(250m);
        GeoAcotado.Distancia(9_999.99m).Should().Be(9_999.99m);
    }

    [Test]
    public void ElTopeExactoDeDistanciaEntraSinTocarse()
    {
        // decimal(8,2) guarda 999.999,99. Acotar ESE valor seria un bug del acotador.
        GeoAcotado.Distancia(999_999.99m).Should().Be(999_999.99m);
    }

    [Test]
    public void UnCentavoMasQueElTopeDeDistanciaSeAcota()
    {
        GeoAcotado.Distancia(1_000_000.00m).Should().Be(999_999.99m);
    }

    [Test]
    public void ElTopeExactoDePrecisionEntraSinTocarse()
    {
        // decimal(5,2) guarda 999,99.
        GeoAcotado.Precision(999.99m).Should().Be(999.99m);
    }

    [Test]
    public void UnaPrecisionDeGpsMaloSeAcota()
    {
        // Un fix por antena puede reportar miles de metros. Hoy la app manda 5.0 fijo, pero el
        // endpoint acepta cualquier numero del cliente.
        GeoAcotado.Precision(1_000m).Should().Be(999.99m);
        GeoAcotado.Precision(50_000m).Should().Be(999.99m);
    }

    [Test]
    public void LaPrecisionNormalPasaIntacta()
    {
        GeoAcotado.Precision(5m).Should().Be(5m);
        GeoAcotado.Precision(10.75m).Should().Be(10.75m);
        GeoAcotado.Precision(250m).Should().Be(250m);
    }

    [Test]
    public void UnNegativoSeTrataComoCeroYNoSeGuarda()
    {
        // Una distancia negativa seria un error de calculo, no un dato. Guardarla propagaria el
        // error; devolver 0 lo contiene.
        GeoAcotado.Distancia(-1m).Should().Be(0m);
        GeoAcotado.Precision(-0.01m).Should().Be(0m);
    }

    [Test]
    public void NingunValorPosibleSeSaleDelRangoDeLaColumna()
    {
        // La propiedad que importa: pase lo que pase, el resultado entra en la columna.
        var extremos = new[]
        {
            decimal.MinValue, -1_000_000m, -1m, 0m, 1m, 999.99m, 1_000m,
            999_999.99m, 1_000_000m, 20_000_000m, decimal.MaxValue
        };

        foreach (var v in extremos)
        {
            GeoAcotado.Distancia(v).Should().BeInRange(0m, GeoAcotado.TopeDistancia,
                $"la distancia {v} tiene que quedar dentro de decimal(8,2)");
            GeoAcotado.Precision(v).Should().BeInRange(0m, GeoAcotado.TopePrecision,
                $"la precision {v} tiene que quedar dentro de decimal(5,2)");
        }
    }

    [Test]
    public void LosTopesSonLosDeLaColumna()
    {
        // Si alguien cambia la precision en AttendanceConfiguration y no toca estas constantes,
        // el acotado queda mal calibrado. Este test deja el numero esperado a la vista.
        GeoAcotado.TopeDistancia.Should().Be(999_999.99m, "decimal(8,2)");
        GeoAcotado.TopePrecision.Should().Be(999.99m, "decimal(5,2)");
    }
}
