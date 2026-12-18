using System.Security.Cryptography;
using System.Text;

namespace CleanArchitecture.Application.Common.Seguridad;

/// <summary>
/// Protege el PIN del empleado del lado del SERVIDOR, antes de guardarlo.
///
/// POR QUE EXISTE: el movil ya hashea el PIN contra el deviceId antes de mandarlo
/// (EnrollmentService._hashPin: sha256(pin + deviceId)), y el servidor guardaba ese valor tal
/// cual y lo comparaba tal cual. O sea que el valor guardado ERA la credencial: cualquiera con
/// lectura de la base —o un backup, o la fila de un log— podia copiarlo y mandarlo a
/// /api/personas/login-pin sin saber el PIN. Es pass-the-hash, y hashear en el cliente no lo
/// evita: solo cambia QUE string hay que robar.
///
/// Peor: el servidor guardaba lo que le llegaba, sea lo que sea. Un cliente que no sea el movil
/// —un curl, por ejemplo— podia mandar el PIN en claro y quedaba en claro en la columna.
///
/// Ahora el servidor aplica SU propio hash con sal aleatoria por persona. El valor guardado deja
/// de servir para loguearse, y deja de importar si el cliente hasheo o no.
///
/// NO CAMBIA EL CONTRATO con el movil: el cliente sigue mandando lo mismo que antes. El servidor
/// hashea arriba de eso.
///
/// LO QUE ESTO NO ARREGLA, y conviene tenerlo claro: un PIN de 6 digitos son un millon de
/// combinaciones, y el hash del proyecto es un SHA-256 con sal, no un KDF lento. Alguien con la
/// base puede recuperar el PIN probando las 10^6 opciones. La defensa real contra eso es el
/// bloqueo por intentos que ya tiene LoginWithPinCommand, mas que el hash. Esto cierra el
/// pass-the-hash, que es lo que convertia una lectura de la base en acceso directo.
///
/// FORMATO: "sal:hash", los dos en base64. La sal va con el valor en vez de en una columna
/// aparte para no necesitar una migracion de esquema (PinCode ya es nvarchar(500)).
/// </summary>
public static class HashDePin
{
    private const char Separador = ':';

    /// <summary>
    /// Devuelve el valor listo para guardar, con su sal adentro.
    /// </summary>
    public static string Proteger(string valorRecibido)
    {
        var sal = GenerarSal();
        return string.Concat(sal, Separador, Hashear(valorRecibido, sal));
    }

    /// <summary>
    /// Compara en tiempo fijo lo que llego contra lo guardado.
    ///
    /// Un valor guardado SIN sal (formato viejo, el hash del cliente crudo) devuelve false a
    /// proposito: es el formato que se esta dejando atras, y aceptarlo seria seguir aceptando un
    /// valor replicable. Quien quede asi se recupera reactivandose. Se puede hacer porque no hay
    /// clientes en produccion; con clientes adentro haria falta una migracion.
    /// </summary>
    public static bool Verificar(string? guardado, string valorRecibido)
    {
        if (string.IsNullOrEmpty(guardado))
        {
            return false;
        }

        var corte = guardado.IndexOf(Separador);
        if (corte <= 0 || corte == guardado.Length - 1)
        {
            return false;
        }

        var sal = guardado[..corte];
        var hashGuardado = guardado[(corte + 1)..];

        return CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(hashGuardado),
            Encoding.UTF8.GetBytes(Hashear(valorRecibido, sal)));
    }

    /// <summary>
    /// true si el valor guardado todavia esta en el formato viejo, sin sal del servidor.
    /// Sirve para poder avisar en los logs en vez de que un rechazo se vea como un PIN mal puesto.
    /// </summary>
    public static bool EsFormatoViejo(string? guardado)
        => !string.IsNullOrEmpty(guardado) && !guardado.Contains(Separador);

    private static string GenerarSal()
    {
        var bytes = new byte[32];
        using var rng = RandomNumberGenerator.Create();
        rng.GetBytes(bytes);
        return Convert.ToBase64String(bytes).Replace(Separador.ToString(), string.Empty);
    }

    private static string Hashear(string valor, string sal)
    {
        using var sha256 = SHA256.Create();
        return Convert.ToBase64String(
            sha256.ComputeHash(Encoding.UTF8.GetBytes(valor + sal)));
    }
}
