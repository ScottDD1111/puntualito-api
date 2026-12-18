using CleanArchitecture.Application.Common.Planillas;
using ClosedXML.Excel;
using FluentAssertions;
using NUnit.Framework;

namespace CleanArchitecture.Application.UnitTests.Planillas;

/// <summary>
/// El lector de la planilla de alta de personas.
///
/// Por que importa: la version anterior leia las celdas POR POSICION (1, 2, 3...) sin mirar
/// el encabezado. Si el cliente reordenaba una columna o insertaba una al medio, se leia el
/// dato de al lado y no fallaba nada: quedaban los apellidos en el puesto, en silencio. Con
/// una planilla que llena el cliente eso no es un caso raro, es el caso.
///
/// Spec: specs/puesta-en-marcha/design.md, seccion 1. Task 023.
/// </summary>
[TestFixture]
public class PlanillaDePersonasTests
{
    /// <summary>Arma un .xlsx en memoria. La primera fila es el encabezado.</summary>
    private static Stream Planilla(string[] encabezados, params string[][] filas)
    {
        using var workbook = new XLWorkbook();
        var hoja = workbook.Worksheets.Add("Personas");

        for (var c = 0; c < encabezados.Length; c++)
        {
            hoja.Cell(1, c + 1).Value = encabezados[c];
        }

        for (var f = 0; f < filas.Length; f++)
        {
            for (var c = 0; c < filas[f].Length; c++)
            {
                hoja.Cell(f + 2, c + 1).Value = filas[f][c];
            }
        }

        var ms = new MemoryStream();
        workbook.SaveAs(ms);
        ms.Position = 0;
        return ms;
    }

    private static readonly string[] Estandar =
        { "Documento", "Nombre", "Apellido", "Grupo", "Turno" };

    // ---------- el email, si viene, tiene que parecer un email ----------

    /// <summary>
    /// En una prueba end-to-end se importo una persona con el email "esto-no-es-un-mail" sin
    /// una sola queja: el campo no se miraba. No es grave —el empleado ficha con documento y
    /// PIN, no con el mail— pero una planilla la llena una persona a mano, y un dato que nadie
    /// valida es un dato que entra mal y se descubre meses despues.
    /// </summary>
    [Test]
    [TestCase("esto-no-es-un-mail")]
    [TestCase("sin-arroba.com")]
    [TestCase("@sindestinatario.com")]
    [TestCase("sin@dominio")]
    [TestCase("con espacio@empresa.com")]
    [TestCase("punto@final.")]
    public void Planilla_ConUnEmailQueNoEsEmail_LoSenala(string email)
    {
        using var archivo = Planilla(
            new[] { "Documento", "Nombre", "Apellido", "Grupo", "Turno", "Email" },
            new[] { "30123456", "Pedro", "Gomez", "Deposito", "MANANA", email });

        var r = PlanillaDePersonas.Leer(archivo);

        r.Filas.Should().BeEmpty("la fila no puede entrar con un email asi");
        r.Problemas.Should().ContainSingle()
            .Which.Problema.Should().Contain("email");
    }

    /// <summary>
    /// Y el que SI es un email entra. Un chequeo que rechaza mails validos seria peor que no
    /// tener chequeo: la planilla la escribe el dueño y no puede pelearse con el formato.
    /// </summary>
    [Test]
    [TestCase("pedro@empresa.com")]
    [TestCase("pedro.gomez@logisticadelplata.com.ar")]
    [TestCase("pedro+turno.noche@empresa.com")]
    [TestCase("p@e.io")]
    public void Planilla_ConUnEmailValido_Entra(string email)
    {
        using var archivo = Planilla(
            new[] { "Documento", "Nombre", "Apellido", "Grupo", "Turno", "Email" },
            new[] { "30123456", "Pedro", "Gomez", "Deposito", "MANANA", email });

        var r = PlanillaDePersonas.Leer(archivo);

        r.Problemas.Should().BeEmpty();
        r.Filas.Should().ContainSingle().Which.Email.Should().Be(email);
    }

    /// <summary>El email es opcional: sin email la fila entra igual.</summary>
    [Test]
    public void Planilla_SinEmail_EntraIgual()
    {
        using var archivo = Planilla(
            new[] { "Documento", "Nombre", "Apellido", "Grupo", "Turno", "Email" },
            new[] { "30123456", "Pedro", "Gomez", "Deposito", "MANANA", "" });

        var r = PlanillaDePersonas.Leer(archivo);

        r.Problemas.Should().BeEmpty();
        r.Filas.Should().ContainSingle().Which.Email.Should().BeNull();
    }

    // ---------- por encabezado, no por posicion ----------

    [Test]
    public void Planilla_ConColumnasDesordenadas_SeLeeIgual()
    {
        // El orden invertido es el caso que la version por posicion leia mal en silencio.
        using var archivo = Planilla(
            new[] { "Grupo", "Turno", "Apellido", "Nombre", "Documento" },
            new[] { "Deposito", "MANANA", "Gomez", "Pedro", "30123456" });

        var r = PlanillaDePersonas.Leer(archivo);

        r.EsValida.Should().BeTrue(r.Error);
        r.Filas.Should().ContainSingle();
        r.Filas[0].Documento.Should().Be("30123456");
        r.Filas[0].Nombre.Should().Be("Pedro");
        r.Filas[0].Apellido.Should().Be("Gomez");
        r.Filas[0].Grupo.Should().Be("Deposito");
    }

    [Test]
    public void Planilla_ConEncabezadosEnMayusculasYConAcentos_SeReconocen()
    {
        using var archivo = Planilla(
            new[] { "DOCUMENTO", " nombre ", "APELLIDO", "Grúpo", "TURNO" },
            new[] { "30123456", "Pedro", "Gomez", "Planta", "MANANA" });

        var r = PlanillaDePersonas.Leer(archivo);

        r.EsValida.Should().BeTrue(r.Error);
        r.Filas.Should().ContainSingle();
        r.Filas[0].Nombre.Should().Be("Pedro");
    }

    [Test]
    public void Planilla_ConColumnaExtraDesconocida_NoRompe()
    {
        // El cliente va a agregar sus propias columnas. No es un error.
        using var archivo = Planilla(
            new[] { "Documento", "Legajo interno", "Nombre", "Apellido", "Grupo", "Turno" },
            new[] { "30123456", "A-99", "Pedro", "Gomez", "Planta", "MANANA" });

        var r = PlanillaDePersonas.Leer(archivo);

        r.EsValida.Should().BeTrue(r.Error);
        r.Filas[0].Nombre.Should().Be("Pedro");
    }

    // ---------- errores estructurales ----------

    [Test]
    public void Planilla_SinColumnaObligatoria_ElErrorNombraLaColumna()
    {
        using var archivo = Planilla(
            new[] { "Documento", "Nombre", "Apellido" },   // falta Grupo
            new[] { "30123456", "Pedro", "Gomez" });

        var r = PlanillaDePersonas.Leer(archivo);

        r.EsValida.Should().BeFalse();
        r.Error.Should().Contain("Grupo",
            "el que llena la planilla no es el que la programo: 'formato invalido' lo deja adivinando");
    }

    [Test]
    public void Planilla_SoloConEncabezado_AvisaQueNoHayDatos()
    {
        using var archivo = Planilla(Estandar);

        var r = PlanillaDePersonas.Leer(archivo);

        r.EsValida.Should().BeFalse();
        r.Error.Should().Contain("datos");
    }

    [Test]
    public void Planilla_QueNoEsUnExcel_DaUnErrorEntendible()
    {
        using var archivo = new MemoryStream("documento,nombre\n123,Pedro"u8.ToArray());

        var r = PlanillaDePersonas.Leer(archivo);

        r.EsValida.Should().BeFalse();
        r.Error.Should().Contain(".xlsx", "el mensaje interno de ClosedXML no le dice nada al cliente");
    }

    // ---------- problemas por fila: se omiten, no abortan ----------

    [Test]
    public void Planilla_FilaConGrupoVacio_QuedaComoProblemaYNoRompe()
    {
        using var archivo = Planilla(Estandar,
            new[] { "30123456", "Pedro", "Gomez", "Planta", "MANANA" },
            new[] { "30999888", "Ana", "Diaz", "", "MANANA" });

        var r = PlanillaDePersonas.Leer(archivo);

        r.EsValida.Should().BeTrue(r.Error);
        r.Filas.Should().ContainSingle("la fila buena se importa igual");
        r.Problemas.Should().ContainSingle();
        r.Problemas[0].NumeroDeFila.Should().Be(3, "tiene que ser el numero del Excel, no el indice");
        r.Problemas[0].Problema.Should().Contain("grupo");
    }

    [Test]
    public void Planilla_DocumentoRepetido_SeDetectaYDiceEnQueFilaEstaba()
    {
        // Este es el que mas importa. Sin esta deteccion, dos filas con el mismo documento
        // violan el indice unico al guardar y se pierde la importacion ENTERA, no la fila:
        // el backend no tiene transacciones por fila.
        using var archivo = Planilla(Estandar,
            new[] { "30123456", "Pedro", "Gomez", "Planta", "MANANA" },
            new[] { "30999888", "Ana", "Diaz", "Planta", "MANANA" },
            new[] { "30123456", "Pedro", "Gomez", "Deposito", "MANANA" });

        var r = PlanillaDePersonas.Leer(archivo);

        r.Filas.Should().HaveCount(2);
        r.Problemas.Should().ContainSingle();
        r.Problemas[0].NumeroDeFila.Should().Be(4);
        r.Problemas[0].Problema.Should().Contain("repetido");
        r.Problemas[0].Detalle.Should().Contain("2", "tiene que decir con cual fila choca");
    }

    [Test]
    public void Planilla_FilaEnBlanco_SeSalteaSinAvisar()
    {
        // Una fila vacia es el final de la planilla o una separacion visual, no un error.
        using var archivo = Planilla(Estandar,
            new[] { "30123456", "Pedro", "Gomez", "Planta", "MANANA" },
            new[] { "", "", "", "" },
            new[] { "30999888", "Ana", "Diaz", "Planta", "MANANA" });

        var r = PlanillaDePersonas.Leer(archivo);

        r.Filas.Should().HaveCount(2);
        r.Problemas.Should().BeEmpty();
    }

    // ---------- opcionales ----------

    [Test]
    public void Planilla_SinColumnasOpcionales_EsValida()
    {
        using var archivo = Planilla(Estandar,
            new[] { "30123456", "Pedro", "Gomez", "Planta", "MANANA" });

        var r = PlanillaDePersonas.Leer(archivo);

        r.EsValida.Should().BeTrue(r.Error);
        r.Filas[0].Email.Should().BeNull();
        r.Filas[0].Puesto.Should().BeNull();
        r.Filas[0].TarifaPorHora.Should().BeNull();
    }

    [Test]
    public void Planilla_TarifaConComaOConPunto_SeLeeIgual()
    {
        // La llena alguien en Argentina, pero el Excel puede estar en cualquier idioma.
        using var archivo = Planilla(
            new[] { "Documento", "Nombre", "Apellido", "Grupo", "Turno", "Tarifa por hora" },
            new[] { "30123456", "Pedro", "Gomez", "Planta", "MANANA", "1500,50" },
            new[] { "30999888", "Ana", "Diaz", "Planta", "MANANA", "1500.50" },
            new[] { "30777666", "Luis", "Paz", "Planta", "MANANA", "1.500,50" },
            new[] { "30555444", "Eva", "Sosa", "Planta", "MANANA", "1,500" },
            new[] { "30333222", "Ivan", "Luna", "Planta", "MANANA", "$ 2000" });

        var r = PlanillaDePersonas.Leer(archivo);

        r.Filas.Should().HaveCount(5, string.Join(" | ", r.Problemas.Select(x => $"fila {x.NumeroDeFila}: {x.Problema}")));
        r.Filas[0].TarifaPorHora.Should().Be(1500.50m, "coma decimal");
        r.Filas[1].TarifaPorHora.Should().Be(1500.50m, "punto decimal");
        r.Filas[2].TarifaPorHora.Should().Be(1500.50m, "punto de miles y coma decimal");
        r.Filas[3].TarifaPorHora.Should().Be(1500m, "un solo separador con tres digitos es de miles");
        r.Filas[4].TarifaPorHora.Should().Be(2000m, "el simbolo de peso se ignora");
    }

    [Test]
    public void Planilla_TarifaQueNoEsNumero_QuedaComoProblema()
    {
        using var archivo = Planilla(
            new[] { "Documento", "Nombre", "Apellido", "Grupo", "Turno", "Tarifa por hora" },
            new[] { "30123456", "Pedro", "Gomez", "Planta", "MANANA", "a convenir" });

        var r = PlanillaDePersonas.Leer(archivo);

        r.Filas.Should().BeEmpty();
        r.Problemas.Should().ContainSingle();
        r.Problemas[0].Problema.Should().Contain("tarifa");
    }

    // ---------- la columna que se saco ----------

    [Test]
    public void Planilla_ConColumnaPassword_NoSeLee()
    {
        // Choca con el modelo de activacion por codigo + PIN: nadie deberia escribir
        // contrasenas en una planilla que circula por mail.
        using var archivo = Planilla(
            new[] { "Documento", "Nombre", "Apellido", "Grupo", "Turno", "Password" },
            new[] { "30123456", "Pedro", "Gomez", "Planta", "MANANA", "secreta123" });

        var r = PlanillaDePersonas.Leer(archivo);

        r.EsValida.Should().BeTrue(r.Error);
        r.Filas.Should().ContainSingle();

        typeof(FilaDePlanilla).GetProperties()
            .Select(p => p.Name)
            .Should().NotContain(n => n.Contains("Password", StringComparison.OrdinalIgnoreCase),
                "la planilla no puede transportar contrasenas");
    }
}
