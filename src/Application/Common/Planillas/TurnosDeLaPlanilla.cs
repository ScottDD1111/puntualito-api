namespace CleanArchitecture.Application.Common.Planillas;

/// <summary>
/// Resuelve la columna Turno de la planilla: que turno le toca a cada grupo y que filas no
/// se pueden importar por culpa del turno.
///
/// Spec: docs/02-modulos.md, modulo 2.
///
/// POR QUE ESTA ACA Y NO EN CADA HANDLER: el preview y la confirmacion tienen que decir
/// exactamente lo mismo. Si el preview acepta una fila que la confirmacion despues omite,
/// el cliente ve "47 correctas" y termina con 44 personas, sin entender por que. Hoy mismo
/// aparecieron tres bugs de este tipo —dos mapas de etiquetas, dos definiciones de zona
/// valida, dos rutas de inicio— asi que la regla vive en UN lugar y los dos la llaman.
///
/// Es puro: no toca la base. Recibe los turnos que existen y devuelve decisiones.
/// </summary>
public static class TurnosDeLaPlanilla
{
    /// <param name="filas">Las filas que ya pasaron la lectura del Excel.</param>
    /// <param name="turnosPorCodigo">Code en MAYUSCULAS -> ShiftTemplateId, los de la empresa.</param>
    public static ResultadoDeTurnos Resolver(
        IReadOnlyList<FilaDePlanilla> filas,
        IReadOnlyDictionary<string, Guid> turnosPorCodigo)
    {
        var problemas = new List<ProblemaDeFila>();
        var filasOmitidas = new HashSet<int>();
        var turnoPorGrupo = new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase);

        // Para poder decir "la fila 8 dice MANANA y esta dice TARDE" en vez de un generico
        // "turnos en conflicto", que obliga a buscar a mano cual es la otra.
        var primeraFilaDelGrupo = new Dictionary<string, (int Fila, string Turno)>(
            StringComparer.OrdinalIgnoreCase);

        var disponibles = turnosPorCodigo.Count == 0
            ? "la empresa no tiene ningun turno activo"
            : $"usa: {string.Join(", ", turnosPorCodigo.Keys.OrderBy(c => c, StringComparer.Ordinal))}";

        foreach (var fila in filas)
        {
            if (!turnosPorCodigo.TryGetValue(fila.Turno, out var shiftTemplateId))
            {
                problemas.Add(new ProblemaDeFila(
                    fila.NumeroDeFila, $"el turno \"{fila.Turno}\" no existe", disponibles));
                filasOmitidas.Add(fila.NumeroDeFila);
                continue;
            }

            var grupo = fila.Grupo.Trim();

            if (!primeraFilaDelGrupo.TryGetValue(grupo, out var primera))
            {
                primeraFilaDelGrupo[grupo] = (fila.NumeroDeFila, fila.Turno);
                turnoPorGrupo[grupo] = shiftTemplateId;
                continue;
            }

            // Un grupo tiene UN horario: es lo que lo hace un grupo. Dos turnos distintos
            // para el mismo grupo no es algo que se pueda resolver eligiendo uno, porque
            // cualquiera de los dos deja mal a la mitad de la gente.
            if (!string.Equals(primera.Turno, fila.Turno, StringComparison.OrdinalIgnoreCase))
            {
                problemas.Add(new ProblemaDeFila(
                    fila.NumeroDeFila,
                    $"el grupo \"{grupo}\" ya tiene otro turno en esta planilla",
                    $"la fila {primera.Fila} dice {primera.Turno} y esta dice {fila.Turno}. " +
                    $"Si de verdad trabajan en turnos distintos, separalos en dos grupos " +
                    $"(por ejemplo \"{grupo} {primera.Turno}\" y \"{grupo} {fila.Turno}\")"));
                filasOmitidas.Add(fila.NumeroDeFila);
            }
        }

        return new ResultadoDeTurnos
        {
            Problemas = problemas,
            FilasOmitidas = filasOmitidas,
            TurnoPorGrupo = turnoPorGrupo,
        };
    }
}

public record ResultadoDeTurnos
{
    /// <summary>Lo que hay que mostrarle al cliente, fila por fila.</summary>
    public IReadOnlyList<ProblemaDeFila> Problemas { get; init; } = Array.Empty<ProblemaDeFila>();

    /// <summary>Numeros de fila que NO se importan. El resto de la planilla si.</summary>
    public IReadOnlySet<int> FilasOmitidas { get; init; } = new HashSet<int>();

    /// <summary>Nombre de grupo -> turno que se le va a asignar. Solo grupos sin conflicto.</summary>
    public IReadOnlyDictionary<string, Guid> TurnoPorGrupo { get; init; }
        = new Dictionary<string, Guid>();
}
