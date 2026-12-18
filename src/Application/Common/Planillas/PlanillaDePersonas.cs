using System.Globalization;
using System.Text;
using ClosedXML.Excel;

namespace CleanArchitecture.Application.Common.Planillas;

/// <summary>
/// Lee la planilla de alta de personas. Puro: no toca la base ni tiene efectos.
///
/// Spec: specs/puesta-en-marcha/design.md, seccion 1.
///
/// POR QUE POR ENCABEZADO Y NO POR POSICION:
/// la version anterior leia worksheet.Cell(row, 1), (row, 2)... por posicion. Si el cliente
/// reordenaba una columna o insertaba una al medio, se leia el dato de al lado y NO fallaba
/// nada: quedaban los apellidos en el puesto y los documentos en el nombre, en silencio.
/// Con una planilla que llena el cliente, eso no es un caso raro: es el caso.
/// </summary>
public static class PlanillaDePersonas
{
    // Los nombres tal como los ve el cliente. El modelo que se descarga (task 027) tiene
    // que emitir EXACTAMENTE estos.
    public const string ColumnaDocumento = "Documento";
    public const string ColumnaNombre = "Nombre";
    public const string ColumnaApellido = "Apellido";
    public const string ColumnaGrupo = "Grupo";
    public const string ColumnaEmail = "Email";
    public const string ColumnaPuesto = "Puesto";
    public const string ColumnaTurno = "Turno";
    public const string ColumnaTarifa = "Tarifa por hora";

    // El Turno es obligatorio: sin el, la persona nace sin horario esperado, el summary
    // queda con IsScheduledToWork=false y el modulo de Reportes muestra CERO aunque haya
    // fichado. La empresa arranca con MANANA, TARDE y NOCHE sembrados, asi que la columna
    // siempre se puede completar.
    private static readonly string[] Obligatorias =
    {
        ColumnaDocumento, ColumnaNombre, ColumnaApellido, ColumnaGrupo, ColumnaTurno
    };

    public static ResultadoDeLectura Leer(Stream archivo)
    {
        try
        {
            using var workbook = new XLWorkbook(archivo);

            var hoja = workbook.Worksheets.FirstOrDefault();
            if (hoja is null)
            {
                return ResultadoDeLectura.Invalida("El archivo no tiene ninguna hoja.");
            }

            var ultimaFila = hoja.LastRowUsed()?.RowNumber() ?? 0;
            if (ultimaFila < 2)
            {
                return ResultadoDeLectura.Invalida(
                    "La planilla no tiene datos: solo se encontro el encabezado.");
            }

            var columnas = MapearEncabezados(hoja);

            // Si falta una columna obligatoria se dice CUAL. "Formato invalido" obliga al
            // cliente a adivinar, y el que llena la planilla no es el que la programo.
            var faltantes = Obligatorias.Where(c => !columnas.ContainsKey(Normalizar(c))).ToList();
            if (faltantes.Count > 0)
            {
                return ResultadoDeLectura.Invalida(
                    faltantes.Count == 1
                        ? $"Falta la columna \"{faltantes[0]}\"."
                        : $"Faltan las columnas: {string.Join(", ", faltantes.Select(f => $"\"{f}\""))}.");
            }

            var filas = new List<FilaDePlanilla>();
            var problemas = new List<ProblemaDeFila>();
            var documentosVistos = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

            for (var nro = 2; nro <= ultimaFila; nro++)
            {
                var documento = Celda(hoja, columnas, ColumnaDocumento, nro);
                var nombre = Celda(hoja, columnas, ColumnaNombre, nro);
                var apellido = Celda(hoja, columnas, ColumnaApellido, nro);
                var grupo = Celda(hoja, columnas, ColumnaGrupo, nro);
                var turno = Celda(hoja, columnas, ColumnaTurno, nro);

                // Una fila entera en blanco no es un problema: es el final de la planilla o
                // una separacion. Se saltea sin avisar.
                if (documento.Length == 0 && nombre.Length == 0 && apellido.Length == 0
                    && grupo.Length == 0 && turno.Length == 0)
                {
                    continue;
                }

                var faltante = PrimeroVacio(
                    (ColumnaDocumento, documento),
                    (ColumnaNombre, nombre),
                    (ColumnaApellido, apellido),
                    (ColumnaGrupo, grupo),
                    (ColumnaTurno, turno));

                if (faltante is not null)
                {
                    problemas.Add(new ProblemaDeFila(nro, $"falta {faltante.ToLowerInvariant()}", null));
                    continue;
                }

                if (documentosVistos.TryGetValue(documento, out var filaPrevia))
                {
                    problemas.Add(new ProblemaDeFila(
                        nro, "documento repetido", $"ya esta en la fila {filaPrevia}"));
                    continue;
                }

                var tarifaCruda = Celda(hoja, columnas, ColumnaTarifa, nro);
                decimal? tarifa = null;
                if (tarifaCruda.Length > 0)
                {
                    if (!TryLeerDecimal(tarifaCruda, out var valor))
                    {
                        problemas.Add(new ProblemaDeFila(
                            nro, "la tarifa por hora no es un numero", tarifaCruda));
                        continue;
                    }
                    tarifa = valor;
                }

                // El email es OPCIONAL —el empleado se loguea con documento + PIN, no con mail—
                // pero si viene, tiene que parecer un mail. Antes no se miraba: en una prueba
                // end-to-end se importo una persona con el email "esto-no-es-un-mail".
                var email = Vacio(Celda(hoja, columnas, ColumnaEmail, nro));
                if (email is not null && !PareceEmail(email))
                {
                    problemas.Add(new ProblemaDeFila(nro, "el email no parece un email", email));
                    continue;
                }

                documentosVistos[documento] = nro;

                filas.Add(new FilaDePlanilla
                {
                    NumeroDeFila = nro,
                    Documento = documento,
                    Nombre = nombre,
                    Apellido = apellido,
                    Grupo = grupo,
                    Email = email,
                    Puesto = Vacio(Celda(hoja, columnas, ColumnaPuesto, nro)),
                    // En mayusculas y sin espacios: el cliente escribe "manana" o " Tarde ".
                    // El codigo del turno se compara despues contra ShiftTemplate.Code.
                    Turno = turno.Trim().ToUpperInvariant(),
                    TarifaPorHora = tarifa,
                });
            }

            return ResultadoDeLectura.Valida(filas, problemas);
        }
        catch (Exception ex)
        {
            // ClosedXML tira de todo cuando el archivo no es un .xlsx (un .csv renombrado,
            // por ejemplo), y el mensaje interno no le dice nada al cliente.
            return ResultadoDeLectura.Invalida(
                $"No se pudo leer el archivo. Verifique que sea un Excel (.xlsx) valido. ({ex.Message})");
        }
    }

    private static Dictionary<string, int> MapearEncabezados(IXLWorksheet hoja)
    {
        var mapa = new Dictionary<string, int>();
        var ultimaColumna = hoja.Row(1).LastCellUsed()?.Address.ColumnNumber ?? 0;

        for (var col = 1; col <= ultimaColumna; col++)
        {
            var titulo = Normalizar(hoja.Cell(1, col).GetString());
            if (titulo.Length > 0 && !mapa.ContainsKey(titulo))
            {
                mapa[titulo] = col;
            }
        }

        return mapa;
    }

    private static string Celda(IXLWorksheet hoja, Dictionary<string, int> columnas, string nombre, int fila)
        => columnas.TryGetValue(Normalizar(nombre), out var col)
            ? hoja.Cell(fila, col).GetString().Trim()
            : string.Empty;

    /// <summary>
    /// Compara encabezados sin distinguir mayusculas, acentos ni espacios de mas, porque el
    /// cliente va a escribir "DOCUMENTO", "Documento " o "Numero de Documento" segun el dia.
    /// </summary>
    private static string Normalizar(string texto)
    {
        var sinAcentos = new string(texto
            .Normalize(NormalizationForm.FormD)
            .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
            .ToArray());

        return string.Join(' ',
            sinAcentos.ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
    }

    private static string? PrimeroVacio(params (string Columna, string Valor)[] campos)
        => campos.FirstOrDefault(c => c.Valor.Length == 0).Columna;

    /// <summary>
    /// Chequeo deliberadamente flojo: algo antes de la arroba, algo despues, un punto en el
    /// dominio y ningun espacio. No valida que el buzon exista ni sigue el RFC al pie —
    /// rechazar un mail valido raro seria peor que aceptar uno raro: la planilla la escribe
    /// una persona y el email no es la credencial de nadie.
    /// </summary>
    private static bool PareceEmail(string valor)
    {
        if (valor.Any(char.IsWhiteSpace))
        {
            return false;
        }

        var partes = valor.Split('@');

        return partes.Length == 2
            && partes[0].Length > 0
            && partes[1].Length >= 3
            && partes[1].Contains('.')
            && !partes[1].StartsWith('.')
            && !partes[1].EndsWith('.');
    }

    private static string? Vacio(string v) => v.Length == 0 ? null : v;

    /// <summary>
    /// Lee un numero tolerando las dos convenciones: "1500,50" y "1500.50".
    ///
    /// NO alcanza con TryParse invariante: ahi la coma se interpreta como separador de
    /// MILES, asi que "1500,50" se lee 150050 — una tarifa cien veces mas alta, sin ningun
    /// error. Es plata, y el error no se ve hasta que sale el reporte de costos.
    ///
    /// Regla: el separador decimal es el ULTIMO que aparece, y el otro es de miles. Eso
    /// resuelve "1.500,50" y "1,500.50" sin ambiguedad.
    ///
    /// Caso ambiguo: un solo separador seguido de EXACTAMENTE tres digitos ("1,500"). Se
    /// toma como miles, porque una tarifa por hora con tres decimales no existe y una de
    /// mil y pico es lo normal.
    /// </summary>
    private static bool TryLeerDecimal(string texto, out decimal valor)
    {
        valor = 0m;

        var limpio = texto.Replace("$", string.Empty).Replace(" ", string.Empty).Trim();
        if (limpio.Length == 0)
        {
            return false;
        }

        var ultimaComa = limpio.LastIndexOf(',');
        var ultimoPunto = limpio.LastIndexOf('.');

        if (ultimaComa >= 0 || ultimoPunto >= 0)
        {
            var posSeparador = Math.Max(ultimaComa, ultimoPunto);
            var hayUnoSolo = (ultimaComa >= 0) ^ (ultimoPunto >= 0);
            var digitosDespues = limpio.Length - posSeparador - 1;

            if (hayUnoSolo && digitosDespues == 3)
            {
                limpio = limpio.Remove(posSeparador, 1);   // era de miles
            }
            else
            {
                var decimalSep = ultimaComa > ultimoPunto ? ',' : '.';
                var milesSep = decimalSep == ',' ? '.' : ',';
                limpio = limpio.Replace(milesSep.ToString(), string.Empty).Replace(decimalSep, '.');
            }
        }

        return decimal.TryParse(
            limpio,
            NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
            CultureInfo.InvariantCulture,
            out valor);
    }
}

public record FilaDePlanilla
{
    public int NumeroDeFila { get; init; }
    public string Documento { get; init; } = string.Empty;
    public string Nombre { get; init; } = string.Empty;
    public string Apellido { get; init; } = string.Empty;
    public string Grupo { get; init; } = string.Empty;

    /// <summary>Codigo del turno, en mayusculas. Se valida contra ShiftTemplate.Code.</summary>
    public string Turno { get; init; } = string.Empty;

    public string? Email { get; init; }
    public string? Puesto { get; init; }
    public decimal? TarifaPorHora { get; init; }
}

/// <summary>Una fila que no se va a importar, y por que. El numero es el del Excel.</summary>
public record ProblemaDeFila(int NumeroDeFila, string Problema, string? Detalle);

public record ResultadoDeLectura
{
    public bool EsValida { get; init; }

    /// <summary>Error ESTRUCTURAL: falta una columna, el archivo no se puede abrir. Aborta todo.</summary>
    public string? Error { get; init; }

    public IReadOnlyList<FilaDePlanilla> Filas { get; init; } = Array.Empty<FilaDePlanilla>();

    /// <summary>Filas que se omiten. NO abortan la importacion: se importa lo bueno.</summary>
    public IReadOnlyList<ProblemaDeFila> Problemas { get; init; } = Array.Empty<ProblemaDeFila>();

    public static ResultadoDeLectura Invalida(string error) => new() { EsValida = false, Error = error };

    public static ResultadoDeLectura Valida(
        IReadOnlyList<FilaDePlanilla> filas,
        IReadOnlyList<ProblemaDeFila> problemas) => new()
        {
            EsValida = true,
            Filas = filas,
            Problemas = problemas,
        };
}
