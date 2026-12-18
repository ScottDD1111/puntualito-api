using System.Security.Cryptography;
using System.Text;

namespace CleanArchitecture.Application.Tenants.Commands.ImportarPersonas;

/// <summary>
/// Ata el paso de confirmacion a la MISMA planilla que el usuario vio en pantalla.
///
/// Spec: specs/puesta-en-marcha/design.md, seccion 5.
///
/// POR QUE ES EL HASH DEL ARCHIVO Y NO UNA CLAVE EN MEMORIA:
/// la alternativa natural es guardar el analisis en un IMemoryCache y entregar una clave.
/// Eso se rompe de dos maneras que no se ven en desarrollo: si el App Service escala a dos
/// instancias, el confirm puede caer en la que no tiene el analisis; y si el proceso
/// recicla entre el preview y el confirm, el analisis desaparece. Las dos fallan
/// exactamente cuando hay carga, que es cuando hay clientes mirando.
///
/// Siendo el hash del contenido, el servidor no guarda nada: recibe el archivo de nuevo y
/// verifica que sea el mismo. Si el usuario corrigio la planilla despues de ver el preview,
/// el hash no coincide y se le pide que vuelva a previsualizar — que es exactamente lo que
/// tiene que pasar.
/// </summary>
public static class TokenDePlanilla
{
    public static string Calcular(byte[] contenido, Guid tenantId)
    {
        using var sha = SHA256.Create();

        // El tenant entra en el hash para que un token no sirva en otra empresa.
        var semilla = Encoding.UTF8.GetBytes(tenantId.ToString("N"));
        var buffer = new byte[semilla.Length + contenido.Length];
        Buffer.BlockCopy(semilla, 0, buffer, 0, semilla.Length);
        Buffer.BlockCopy(contenido, 0, buffer, semilla.Length, contenido.Length);

        return Convert.ToHexString(sha.ComputeHash(buffer));
    }

    /// <summary>Comparacion en tiempo constante: es un verificador, no un string cualquiera.</summary>
    public static bool Coincide(string? tokenRecibido, byte[] contenido, Guid tenantId)
    {
        if (string.IsNullOrWhiteSpace(tokenRecibido))
        {
            return false;
        }

        var esperado = Calcular(contenido, tenantId);

        return CryptographicOperations.FixedTimeEquals(
            Encoding.ASCII.GetBytes(esperado),
            Encoding.ASCII.GetBytes(tokenRecibido.Trim().ToUpperInvariant()));
    }
}
