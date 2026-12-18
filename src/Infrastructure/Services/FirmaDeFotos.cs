using System.Security.Cryptography;
using System.Text;
using CleanArchitecture.Application.Common.Interfaces;
using Microsoft.Extensions.Configuration;

namespace CleanArchitecture.Infrastructure.Services;

/// <summary>
/// HMAC-SHA256 sobre el path y el vencimiento. Ver IFirmaDeFotos para el por que.
///
/// LA CLAVE SE DERIVA de la del JWT en vez de ser un secreto nuevo. Razones: no hay que
/// aprovisionar nada en Key Vault para que esto funcione, y la derivacion con etiqueta hace que
/// las dos claves sean independientes —con la firma de una foto no se puede forjar un token, ni
/// al reves—. Rotar el secreto del JWT invalida tambien las URLs firmadas, que es lo correcto.
///
/// NUNCA una clave hardcodeada: si falta la configuracion, esto revienta al construirse y el
/// backend no arranca. Es a proposito. Un fallback silencioso a una clave fija convierte la
/// firma en decoracion.
/// </summary>
public class FirmaDeFotos : IFirmaDeFotos
{
    /// <summary>
    /// Cuanto vale una URL firmada. Suficiente para cargar una pantalla y volver a ella; corto
    /// para que una URL que se filtre —en un log, en el historial, en un chat— no sirva manana.
    /// </summary>
    public static readonly TimeSpan Validez = TimeSpan.FromMinutes(30);

    private const string Etiqueta = "puntualito:firma-de-fotos:v1";

    private readonly byte[] _clave;

    public FirmaDeFotos(IConfiguration configuration)
    {
        var secretoJwt = configuration["Jwt:SecretKey"];

        if (string.IsNullOrWhiteSpace(secretoJwt))
        {
            throw new InvalidOperationException(
                "Falta Jwt:SecretKey: sin eso no se pueden firmar las URLs de las fotos.");
        }

        using var derivador = new HMACSHA256(Encoding.UTF8.GetBytes(secretoJwt));
        _clave = derivador.ComputeHash(Encoding.UTF8.GetBytes(Etiqueta));
    }

    public string? Firmar(string? photoPath)
    {
        if (string.IsNullOrWhiteSpace(photoPath))
        {
            return photoPath;
        }

        // Una URL absoluta la sirve otro, no nosotros: no hay nada que firmar.
        if (photoPath.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
            || photoPath.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            return photoPath;
        }

        var vence = DateTimeOffset.UtcNow.Add(Validez).ToUnixTimeSeconds();
        var firma = Calcular(photoPath, vence);

        var separador = photoPath.Contains('?') ? '&' : '?';
        return $"{photoPath}{separador}exp={vence}&sig={firma}";
    }

    public bool EsValida(string photoPath, long vence, string firma)
    {
        if (string.IsNullOrWhiteSpace(photoPath) || string.IsNullOrWhiteSpace(firma))
        {
            return false;
        }

        if (DateTimeOffset.FromUnixTimeSeconds(vence) < DateTimeOffset.UtcNow)
        {
            return false;
        }

        // Tiempo fijo: con == el tiempo de respuesta filtra cuantos caracteres acertaste.
        return CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(Calcular(photoPath, vence)),
            Encoding.UTF8.GetBytes(firma));
    }

    private string Calcular(string photoPath, long vence)
    {
        using var hmac = new HMACSHA256(_clave);

        // El \n separa los dos campos: sin el, ("a/b", 12) y ("a/b1", 2) firmarian igual.
        var firma = hmac.ComputeHash(Encoding.UTF8.GetBytes($"{photoPath}\n{vence}"));

        return Convert.ToBase64String(firma)
            .Replace('+', '-').Replace('/', '_').TrimEnd('=');
    }
}
