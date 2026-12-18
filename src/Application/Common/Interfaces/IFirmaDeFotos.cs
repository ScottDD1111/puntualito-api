namespace CleanArchitecture.Application.Common.Interfaces;

/// <summary>
/// Firma y verifica las URLs de las fotos.
///
/// POR QUE EXISTE: /api/photos servia la foto de la cara de cualquier persona del sistema SIN
/// TOKEN y sin chequeo de empresa —`MapGroup("/api/photos")` sin `RequireAuthorization()`—, con
/// la sola guarda de que el path no tuviera "..". Cualquiera con un path valido se llevaba la
/// cara de un empleado de cualquier empresa.
///
/// No se arregla pidiendo el header Authorization porque el frontend las carga con
/// `&lt;img src="..."&gt;` en seis componentes, y un `img` no manda headers: pedirlo rompe todos los
/// avatares. La salida es que la autorizacion viaje EN la URL.
///
/// Quien ya probo que puede ver a esa persona —porque la consulta que le devolvio la ficha ya
/// paso por el filtro de empresa— recibe la URL ya firmada. El endpoint solo verifica la firma:
/// no necesita saber quien es el que pide, porque la firma es la prueba.
/// </summary>
public interface IFirmaDeFotos
{
    /// <summary>
    /// Agrega la firma y el vencimiento al path de la foto. Devuelve el mismo valor si viene
    /// vacio o si ya es una URL absoluta (hay fotos servidas desde afuera).
    /// </summary>
    string? Firmar(string? photoPath);

    /// <summary>
    /// true si la firma corresponde a ese path y todavia no vencio.
    /// </summary>
    bool EsValida(string photoPath, long vence, string firma);
}
