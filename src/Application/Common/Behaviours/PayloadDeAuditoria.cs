using System.Collections;
using System.Reflection;

namespace CleanArchitecture.Application.Common.Behaviours;

/// <summary>
/// Deja un command listo para guardarse en AuditLog.NewValues sin llevarse secretos ni archivos.
///
/// POR QUE EXISTE: AuditLoggingBehaviour pasaba el command COMPLETO y AuditLogService lo
/// serializa con JsonSerializer.Serialize sin opciones ni filtros. Como ningun command usa
/// [NoAudit], en la tabla AuditLog terminaban:
///
///   - la contrasena EN CLARO de LoginPersonaCommand.Password y UpdatePersonaCommand.NewPassword
///     (es el request, no la entidad: se guarda ANTES de hashearse);
///   - el PinCode de activacion, login y enrolamiento, que no es "solo un hash": el login lo
///     compara tal cual contra el valor guardado, asi que el hash ES la credencial;
///   - las ApiKey de los dos commands de Device;
///   - la planilla Excel entera en base64 (PreviewImportCommand/ConfirmImportCommand.Contenido),
///     con los nombres y documentos de toda la empresa, una copia por cada preview.
///
/// Y eso no queda solo en la base: GetAuditLogDetailsQuery devuelve NewValues crudo por API.
///
/// CRITERIO: se conserva la fila de auditoria —interesa saber QUE se hizo y quien— y se tapa el
/// valor secreto. Poner [NoAudit] en esos commands seria lo contrario: se perderia justo la
/// auditoria de los logins, que es la que mas se quiere tener.
///
/// Ante la duda, TAPA. Tapar de mas solo cuesta un campo menos en un log; tapar de menos cuesta
/// una credencial en texto plano.
/// </summary>
public static class PayloadDeAuditoria
{
    private const string Tapado = "***";
    private const int ProfundidadMaxima = 3;

    /// <summary>
    /// Fragmentos de nombre de propiedad que se tapan. Se compara en minusculas y por "contiene",
    /// a proposito: "pin" tambien agarra PinCode y PinHash, y que se tape de mas un campo que se
    /// llame parecido es un costo que no duele.
    /// </summary>
    private static readonly string[] NombresSensibles =
    {
        "password", "passwd", "pwd", "contrasena", "contraseña",
        "pin", "token", "secret", "apikey", "api_key", "credential", "hash",
    };

    /// <summary>
    /// Tipos que no tiene sentido guardar en un log: archivos subidos y streams. Los byte[] ademas
    /// se serializan como base64, asi que una planilla entra completa en la fila.
    /// </summary>
    private static bool EsContenidoDeArchivo(Type tipo) =>
        tipo == typeof(byte[]) || typeof(Stream).IsAssignableFrom(tipo);

    public static object? Sanear(object? valor) => Sanear(valor, 0);

    private static object? Sanear(object? valor, int profundidad)
    {
        if (valor is null)
        {
            return null;
        }

        var tipo = valor.GetType();

        if (EsSimple(tipo))
        {
            return valor;
        }

        if (EsContenidoDeArchivo(tipo))
        {
            return valor is byte[] bytes ? $"<{bytes.Length} bytes, no se guardan>" : "<contenido, no se guarda>";
        }

        if (profundidad >= ProfundidadMaxima)
        {
            // Corta grafos profundos y, sobre todo, ciclos: una referencia circular haria
            // explotar la serializacion, y el catch del behavior se come la excepcion, asi que
            // el log se perderia entero y en silencio.
            return "<...>";
        }

        if (valor is IEnumerable lista)
        {
            var items = new List<object?>();
            foreach (var item in lista)
            {
                if (items.Count == 20)
                {
                    items.Add("<...>");
                    break;
                }
                items.Add(Sanear(item, profundidad + 1));
            }
            return items;
        }

        var salida = new Dictionary<string, object?>();

        foreach (var propiedad in tipo.GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            if (!propiedad.CanRead || propiedad.GetIndexParameters().Length > 0)
            {
                continue;
            }

            if (EsSensible(propiedad.Name))
            {
                salida[propiedad.Name] = Tapado;
                continue;
            }

            try
            {
                salida[propiedad.Name] = Sanear(propiedad.GetValue(valor), profundidad + 1);
            }
            catch (Exception ex)
            {
                // Una propiedad calculada que tira no puede voltear la auditoria entera.
                salida[propiedad.Name] = $"<no se pudo leer: {ex.GetType().Name}>";
            }
        }

        return salida;
    }

    private static bool EsSensible(string nombre)
    {
        var n = nombre.ToLowerInvariant();
        return NombresSensibles.Any(s => n.Contains(s, StringComparison.Ordinal));
    }

    private static bool EsSimple(Type tipo)
    {
        var real = Nullable.GetUnderlyingType(tipo) ?? tipo;

        return real.IsPrimitive
            || real.IsEnum
            || real == typeof(string)
            || real == typeof(decimal)
            || real == typeof(Guid)
            || real == typeof(DateTime)
            || real == typeof(DateTimeOffset)
            || real == typeof(TimeSpan)
            || real == typeof(DateOnly)
            || real == typeof(TimeOnly);
    }
}
