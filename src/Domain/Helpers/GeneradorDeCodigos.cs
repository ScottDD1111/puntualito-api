using System.Security.Cryptography;

namespace CleanArchitecture.Domain.Helpers;

/// <summary>
/// Genera los codigos de activacion.
///
/// Spec: specs/puesta-en-marcha/design.md, seccion 3.
/// </summary>
public static class GeneradorDeCodigos
{
    /// <summary>
    /// El alfabeto, SIN los caracteres que se confunden leyendo de un papel: 0 contra O, y
    /// 1 contra I contra L. Un codigo que se tipea mal tres veces es un llamado del empleado
    /// al dueno, y del dueno a nosotros.
    /// </summary>
    public const string Alfabeto = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";

    public const int Largo = 8;

    /// <summary>
    /// Aleatorio criptografico, no Random: el codigo es una credencial. Con Random, conocer
    /// un codigo y el momento en que se genero el lote permite predecir los demas.
    /// </summary>
    public static string Generar()
    {
        var chars = new char[Largo];

        for (var i = 0; i < Largo; i++)
        {
            chars[i] = Alfabeto[RandomNumberGenerator.GetInt32(Alfabeto.Length)];
        }

        return new string(chars);
    }

    /// <summary>
    /// Normaliza lo que tipeo la persona: mayusculas y sin espacios ni guiones, que es como
    /// la gente copia algo de un papel.
    /// </summary>
    public static string Normalizar(string? codigo)
        => new((codigo ?? string.Empty)
            .ToUpperInvariant()
            .Where(c => !char.IsWhiteSpace(c) && c != '-')
            .ToArray());
}
