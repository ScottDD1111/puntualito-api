using CleanArchitecture.Infrastructure.Data;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using NUnit.Framework;

namespace CleanArchitecture.Application.UnitTests.Migrations;

/// <summary>
/// Guardas sobre la cadena de migraciones.
///
/// POR QUÉ ESTO TIENE UN TEST: durante meses no se pudo armar una base desde cero. La
/// migración que creaba las tablas estaba fechada nueve días DESPUÉS de otras que alteraban
/// esas mismas tablas, y EF las aplica por timestamp: intentaba el ALTER antes del CREATE y
/// moría con error 4902. Encima 6 de las 15 migraciones no tenían su `.Designer.cs`, así que
/// EF ni sabía que existían.
///
/// Nada de eso daba señal: el arranque llama a MigrateAsync dentro de un try/catch que se
/// traga la excepción, y la base quedaba a medio armar. Se convivió con eso generando el
/// esquema por un camino paralelo, y la documentación terminó llamando "vía oficial" al
/// workaround.
///
/// El origen fue el procedimiento, no un descuido: se documentaba escribir las migraciones
/// A MANO. Una migración escrita a mano no trae `.Designer.cs` ni actualiza el snapshot, y
/// esas son exactamente las dos cosas que se rompieron. Estos tests existen para que la
/// próxima vez el CI avise en vez de que se descubra el día que haya que levantar un ambiente.
/// </summary>
[TestFixture]
public class CadenaDeMigracionesTests
{
    private static ApplicationDbContext NuevoContexto()
    {
        // Sin cadena de conexión a propósito: las dos comprobaciones son sobre el modelo y los
        // archivos, no contra una base. Así el test corre en el CI sin SQL Server.
        var opciones = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlServer()
            .Options;

        return new ApplicationDbContext(opciones);
    }

    private static DirectoryInfo CarpetaDeMigraciones()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);

        while (dir is not null && !dir.EnumerateFiles("*.sln").Any())
        {
            dir = dir.Parent;
        }

        dir.Should().NotBeNull("el test necesita ubicar la raíz del repo para leer las migraciones");

        var migraciones = new DirectoryInfo(
            Path.Combine(dir!.FullName, "src", "Infrastructure", "Data", "Migrations"));

        migraciones.Exists.Should().BeTrue($"no se encontró {migraciones.FullName}");

        return migraciones;
    }

    /// <summary>
    /// Lo que el snapshot dice que hay tiene que ser lo que el modelo dice que hay. Si alguien
    /// agrega una propiedad o cambia una precisión y no genera la migración, acá se cae.
    /// </summary>
    [Test]
    public void ElModeloNoTieneCambiosSinMigrar()
    {
        using var contexto = NuevoContexto();

        contexto.Database.HasPendingModelChanges().Should().BeFalse(
            "hay cambios en las entidades que ninguna migración refleja; una base nueva " +
            "quedaría con un esquema distinto al que espera el código. Generalos con " +
            "`dotnet ef migrations add <Nombre>`");
    }

    /// <summary>
    /// El `[Migration]` vive en el `.Designer.cs`. Sin ese archivo EF no descubre la migración:
    /// no la aplica, no la lista y no avisa. Desaparece en silencio, que es como se llegó a
    /// tener seis migraciones invisibles.
    /// </summary>
    [Test]
    public void TodaMigracionEnDiscoEsVisibleParaEf()
    {
        var carpeta = CarpetaDeMigraciones();

        var enDisco = carpeta.GetFiles("*.cs")
            .Where(f => !f.Name.EndsWith(".Designer.cs", StringComparison.Ordinal))
            .Where(f => !f.Name.Contains("ModelSnapshot", StringComparison.Ordinal))
            .Select(f => Path.GetFileNameWithoutExtension(f.Name))
            .OrderBy(n => n, StringComparer.Ordinal)
            .ToList();

        enDisco.Should().NotBeEmpty("tiene que haber al menos la migración que crea el esquema");

        foreach (var migracion in enDisco)
        {
            File.Exists(Path.Combine(carpeta.FullName, $"{migracion}.Designer.cs"))
                .Should().BeTrue(
                    $"{migracion} no tiene su .Designer.cs, así que EF no la ve y nunca la " +
                    "va a aplicar. Las migraciones se generan con `dotnet ef migrations add`, " +
                    "no se escriben a mano");
        }

        using var contexto = NuevoContexto();

        contexto.Database.GetMigrations()
            .OrderBy(n => n, StringComparer.Ordinal)
            .Should().Equal(enDisco,
                "EF tiene que conocer exactamente las migraciones que hay en disco");
    }

    /// <summary>
    /// EF aplica por orden de timestamp, no por dependencia. Si la migración que CREA las tablas
    /// no es la primera, el resto corre antes y falla contra tablas que todavía no existen.
    /// </summary>
    [Test]
    public void LaMigracionQueCreaElEsquemaEsLaPrimera()
    {
        var carpeta = CarpetaDeMigraciones();

        var creanTablas = carpeta.GetFiles("*.cs")
            .Where(f => !f.Name.EndsWith(".Designer.cs", StringComparison.Ordinal))
            .Where(f => !f.Name.Contains("ModelSnapshot", StringComparison.Ordinal))
            .Where(f => File.ReadAllText(f.FullName).Contains("CreateTable(", StringComparison.Ordinal))
            .Select(f => Path.GetFileNameWithoutExtension(f.Name))
            .OrderBy(n => n, StringComparer.Ordinal)
            .ToList();

        using var contexto = NuevoContexto();
        var primera = contexto.Database.GetMigrations()
            .OrderBy(n => n, StringComparer.Ordinal)
            .First();

        creanTablas.Should().NotBeEmpty();
        creanTablas.First().Should().Be(primera,
            "la migración que crea tablas tiene que ser la más vieja de la cadena; si no, EF " +
            "intenta alterar tablas que todavía no se crearon y el arranque muere con 4902");
    }
}
