using CleanArchitecture.Domain.Entities;
using FluentAssertions;
using NUnit.Framework;

namespace CleanArchitecture.Domain.UnitTests.Entities;

/// <summary>
/// Que las columnas de biometria no vuelvan a afirmar una verificacion que no ocurrio.
///
/// POR QUE ESTO TIENE TESTS: `BiometricConfidence` era `decimal` no nullable y el handler de
/// marcaje la llenaba con una CONSTANTE por modo de grupo:
///
///     "SELF_SERVICE"        => 1.0m
///     "SUPERVISOR_ASSISTED" => tiene foto ? 0.95m : 0.7m
///     _                     => 0.8m
///
/// Nada de eso salia de comparar nada. El servidor NO verifica biometria —el reconocimiento
/// facial es 100% on-device y su resultado nunca llega al backend— asi que cada marca quedaba
/// guardada con una confianza inventada. En la base local habia 21 marcas afirmando 1.00.
///
/// Un numero inventado en una columna llamada "confianza" es peor que la ausencia del dato,
/// porque el que lo lea va a creer que algo se midio. Y nadie lo iba a notar: verifique que
/// ningun codigo DECIDE en base a estos campos y que ninguna pantalla los muestra. Son columnas
/// de auditoria de solo escritura, que es justo donde una mentira sobrevive mas tiempo.
///
/// El test es de tipos y no de comportamiento a proposito: lo que hay que impedir es que alguien
/// las vuelva no-nullables, porque en ese momento el compilador lo obliga a inventar un valor.
/// </summary>
[TestFixture]
public class BiometriaSinVerificarTests
{
    [Test]
    public void LaConfianzaPuedeSerNull()
    {
        var propiedad = typeof(Attendance).GetProperty(nameof(Attendance.BiometricConfidence))!;

        propiedad.PropertyType.Should().Be(typeof(decimal?),
            "si vuelve a ser decimal no-nullable, el compilador obliga a poner un numero y " +
            "el unico numero disponible es uno inventado");
    }

    [Test]
    public void ElUmbralPuedeSerNull()
    {
        var propiedad = typeof(Attendance).GetProperty(nameof(Attendance.BiometricThresholdUsed))!;

        propiedad.PropertyType.Should().Be(typeof(decimal?));
    }

    [Test]
    public void UnaMarcaNuevaNoAfirmaNingunaConfianza()
    {
        // El default del tipo. Si alguien le pone un inicializador con un numero, falla aca.
        var marca = new Attendance { PhysicalDeviceId = "celular-de-prueba" };

        marca.BiometricConfidence.Should().BeNull();
        marca.BiometricThresholdUsed.Should().BeNull();
        marca.BiometricPassed.Should().BeNull();
    }

    [Test]
    public void SigueSiendoPosibleGuardarUnValorRealElDiaQueSeVerifique()
    {
        // Null significa "no se midio", no "esta columna murio". Cuando exista verificacion del
        // lado del servidor, el valor se escribe aca.
        var marca = new Attendance
        {
            PhysicalDeviceId = "celular-de-prueba",
            BiometricConfidence = 0.87m,
            BiometricThresholdUsed = 0.75m
        };

        marca.BiometricConfidence.Should().Be(0.87m);
        marca.BiometricThresholdUsed.Should().Be(0.75m);
    }

    [Test]
    public void ElResultadoDeLaVerificacionPuedeSerNull()
    {
        // La deuda se pago: antes era `bool` con default `true`, asi que TODA marca afirmaba
        // haber pasado un control biometrico. Y este no era invisible como los otros dos: el
        // frontend lo pintaba de VERDE en la ficha de la persona y en la tabla de asistencias,
        // con el porcentaje de confianza al lado. Un empleado que nunca puso la cara aparecia
        // con un badge verde que decia 100%.
        var propiedad = typeof(Attendance).GetProperty(nameof(Attendance.BiometricPassed))!;

        propiedad.PropertyType.Should().Be(typeof(bool?));
    }

    [Test]
    public void FalseSignificaQueFalloYEsUnaAfirmacionDistintaDeNull()
    {
        // Por eso nullable y no `false`: "se verifico y fallo" tambien seria mentira hoy.
        // Son TRES estados y el frontend ahora dibuja los tres.
        var sinVerificar = new Attendance { PhysicalDeviceId = "celular-de-prueba" };
        var fallo = new Attendance { PhysicalDeviceId = "celular-de-prueba", BiometricPassed = false };
        var paso = new Attendance { PhysicalDeviceId = "celular-de-prueba", BiometricPassed = true };

        sinVerificar.BiometricPassed.Should().BeNull();
        fallo.BiometricPassed.Should().BeFalse();
        paso.BiometricPassed.Should().BeTrue();
    }
}
