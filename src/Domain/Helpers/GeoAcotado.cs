namespace CleanArchitecture.Domain.Helpers;

/// <summary>
/// Acota las medidas de geolocalizacion a lo que la columna puede guardar.
///
/// POR QUE EXISTE: en SQL Server un decimal que no entra en la precision declarada NO se
/// trunca. Tira error 8115 y la operacion entera falla. Y las dos columnas son chicas:
///
///   Attendances.GeoDistanceMeters   decimal(8,2)  -> tope    999.999,99 m  (~1.000 km)
///   Attendances.GeoAccuracy         decimal(5,2)  -> tope        999,99 m
///
/// El caso que lo dispara no es un empleado de viaje: es una ubicacion de grupo guardada en
/// (0,0). El validador aceptaba lat=0 y lng=0 porque 0 esta "entre -90 y 90", y las coordenadas
/// son decimal no nullable, asi que una ubicacion creada sin coordenadas queda en el Golfo de
/// Guinea: unos 7.000.000 de metros desde Argentina. No desborda una marca aislada, desbordan
/// TODAS las de ese grupo, siempre.
///
/// Y el peor lugar donde eso explota es el /sync: el try/catch por item solo envuelve el armado
/// en memoria, pero el write es un unico SaveChanges para todo el lote. Una sola marca pasada de
/// rango tira el lote completo con un 500, se pierden tambien las marcas buenas, y como el movil
/// reintiende los pendientes sin tope de intentos, ese telefono no vuelve a sincronizar nunca.
/// Una ubicacion mal cargada deja un celular muerto.
///
/// POR QUE ACOTAR Y NO ENSANCHAR: por encima del tope el valor ya no significa nada. El radio
/// maximo de una geocerca son 10.000 m (lo valida CreateGroupLocationCommandValidator), asi que
/// cualquier distancia mayor es igual de "afuera": 1.000 km y 7.000 km dicen lo mismo. Preferir
/// el dato exacto sobre que la marca entre seria elegir la precision de un numero que nadie mira
/// por encima de que el empleado pueda fichar.
///
/// SI SE CAMBIA LA PRECISION de esas columnas, hay que cambiar estas constantes. Viven en
/// Infrastructure/Data/Configurations/AttendanceConfiguration.cs.
/// </summary>
public static class GeoAcotado
{
    /// <summary>decimal(8,2): 6 digitos enteros y 2 decimales.</summary>
    public const decimal TopeDistancia = 999_999.99m;

    /// <summary>decimal(5,2): 3 digitos enteros y 2 decimales.</summary>
    public const decimal TopePrecision = 999.99m;

    /// <summary>
    /// La distancia a la ubicacion mas cercana, en metros. Negativo no existe, asi que un
    /// valor negativo se trata como 0 en vez de guardarse: seria un error de calculo, no un dato.
    /// </summary>
    public static decimal Distancia(decimal metros) => Acotar(metros, TopeDistancia);

    /// <summary>
    /// La precision que reporto el GPS, en metros. Viene del cliente y nadie la valida: hoy la
    /// app Flutter manda 5.0 fijo, pero el endpoint acepta cualquier numero.
    /// </summary>
    public static decimal Precision(decimal metros) => Acotar(metros, TopePrecision);

    private static decimal Acotar(decimal valor, decimal tope)
    {
        if (valor < 0) return 0m;
        return valor > tope ? tope : valor;
    }
}
