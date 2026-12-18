using System.Text.Json;
using CleanArchitecture.Application.Attendances.Commands.MarkAttendance;
using FluentAssertions;
using NUnit.Framework;

namespace CleanArchitecture.Web.UnitTests;

/// <summary>
/// Que le pasa a un timestamp que llega SIN `Z`.
///
/// POR QUE ESTO TIENE TESTS: el movil subia la hora de pared local sin sufijo, y
/// <c>MarkAttendanceCommandHandler</c> hace
/// <c>DateTime.SpecifyKind(request.Timestamp, DateTimeKind.Utc)</c>: **reetiqueta sin
/// convertir**. Resultado: toda marca que pasaba por la cola offline quedaba guardada
/// corrida por el offset del dispositivo —tres horas en Argentina y Uruguay— sin que
/// nada avisara. El cliente ya se arreglo; esto fija la razon por la que tenia que
/// arreglarse, para que no se discuta de nuevo si alcanza con mandar hora local.
///
/// Esto NO es una propuesta de cambiar el servidor. Asumir UTC cuando el string no dice
/// nada es una decision defendible y hay clientes viejos que dependen de ella. Lo que
/// documenta es el filo: **el que manda tiene que poner la `Z`**, porque aca ya no hay
/// forma de distinguir una hora local de una UTC.
/// </summary>
[TestFixture]
public class TimestampSinSufijoTests
{
    private static MarkAttendanceCommand Deserializar(string timestampJson)
    {
        var json = $$"""
        {
          "personId": "4067865d-db0b-442b-aefd-ebe7c2bd9913",
          "attendanceType": 1,
          "timestamp": "{{timestampJson}}",
          "physicalDeviceId": "PRUEBA"
        }
        """;

        return JsonSerializer.Deserialize<MarkAttendanceCommand>(
            json,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
    }

    [Test]
    public void ConLaZ_llega_marcado_como_Utc_y_el_instante_se_conserva()
    {
        var cmd = Deserializar("2026-10-28T00:37:40.000Z");

        cmd.Timestamp.Kind.Should().Be(DateTimeKind.Utc);
        DateTime.SpecifyKind(cmd.Timestamp, DateTimeKind.Utc)
            .Should().Be(new DateTime(2026, 10, 28, 0, 37, 40, DateTimeKind.Utc));
    }

    [Test]
    public void SinSufijo_llega_como_Unspecified()
    {
        var cmd = Deserializar("2026-10-27T21:37:40.000");

        // Aca se pierde la informacion: el servidor ya no sabe de que huso venia.
        cmd.Timestamp.Kind.Should().Be(DateTimeKind.Unspecified);
    }

    [Test]
    public void SinSufijo_el_SpecifyKind_del_handler_lo_guarda_corrido()
    {
        // El MISMO instante, mandado de las dos formas por un dispositivo en UTC-3.
        var conZ = Deserializar("2026-10-28T00:37:40.000Z");
        var sinZ = Deserializar("2026-10-27T21:37:40.000");

        // Linea 240 de MarkAttendanceCommandHandler, textual.
        var guardadoConZ = DateTime.SpecifyKind(conZ.Timestamp, DateTimeKind.Utc);
        var guardadoSinZ = DateTime.SpecifyKind(sinZ.Timestamp, DateTimeKind.Utc);

        guardadoConZ.Should().NotBe(guardadoSinZ,
            "era el mismo instante y quedaron guardados distinto");
        (guardadoConZ - guardadoSinZ).Should().Be(TimeSpan.FromHours(3),
            "exactamente el offset del dispositivo: eso es lo que se perdia");
    }
}
