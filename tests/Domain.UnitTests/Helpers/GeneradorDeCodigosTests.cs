using CleanArchitecture.Domain.Helpers;
using FluentAssertions;
using NUnit.Framework;

namespace CleanArchitecture.Domain.UnitTests.Helpers;

/// <summary>
/// El codigo de activacion se lee de un papel arrugado y se tipea en un celular.
///
/// Spec: specs/puesta-en-marcha/design.md, seccion 3. Task 025.
/// </summary>
[TestFixture]
public class GeneradorDeCodigosTests
{
    [Test]
    public void Codigo_NoContieneCaracteresAmbiguos()
    {
        // 0 contra O, y 1 contra I contra L. Un codigo que se tipea mal tres veces es un
        // llamado del empleado al dueno, y del dueno a nosotros.
        var prohibidos = new[] { '0', 'O', '1', 'I', 'L' };

        for (var i = 0; i < 1000; i++)
        {
            GeneradorDeCodigos.Generar().Should().NotContainAny(prohibidos.Select(c => c.ToString()).ToArray());
        }
    }

    [Test]
    public void Codigo_TieneOchoCaracteresEnMayuscula()
    {
        var codigo = GeneradorDeCodigos.Generar();

        codigo.Should().HaveLength(8);
        codigo.Should().Be(codigo.ToUpperInvariant());
    }

    [Test]
    public void Codigo_MilGeneraciones_PracticamenteNoRepite()
    {
        // No es una prueba de unicidad garantizada (eso lo da el indice unico), sino de que
        // el generador no esta devolviendo siempre lo mismo ni con poca entropia.
        var generados = Enumerable.Range(0, 1000).Select(_ => GeneradorDeCodigos.Generar()).ToList();

        generados.Distinct().Should().HaveCount(1000);
    }

    [Test]
    public void Codigo_UsaTodoElAlfabeto()
    {
        // Si el generador tuviera un sesgo (por ejemplo un modulo mal hecho), algunos
        // caracteres no saldrian nunca y el espacio real seria mucho menor al calculado.
        var vistos = new HashSet<char>();

        for (var i = 0; i < 5000; i++)
        {
            foreach (var c in GeneradorDeCodigos.Generar())
            {
                vistos.Add(c);
            }
        }

        vistos.Should().BeEquivalentTo(GeneradorDeCodigos.Alfabeto.ToCharArray());
    }

    [TestCase("k7m4-xq9p", "K7M4XQ9P")]
    [TestCase("  K7M4XQ9P  ", "K7M4XQ9P")]
    [TestCase("k7m4 xq9p", "K7M4XQ9P")]
    public void Normalizar_LimpiaComoLaGenteCopiaDeUnPapel(string tipeado, string esperado)
    {
        GeneradorDeCodigos.Normalizar(tipeado).Should().Be(esperado);
    }

    [Test]
    public void Normalizar_Null_NoRompe()
    {
        GeneradorDeCodigos.Normalizar(null).Should().BeEmpty();
    }
}
