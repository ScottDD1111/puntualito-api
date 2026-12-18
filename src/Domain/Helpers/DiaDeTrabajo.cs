using CleanArchitecture.Domain.Enums;

namespace CleanArchitecture.Domain.Helpers;

/// <summary>
/// Traduce el dia de la semana de .NET al del dominio.
///
/// Son dos numeraciones distintas, y la diferencia es de UN solo dia:
///
///   System.DayOfWeek:  Sunday=0, Monday=1, ... Saturday=6
///   WorkDayOfWeek:     Monday=1, ... Saturday=6, Sunday=7
///
/// De lunes a sabado los valores coinciden por casualidad, asi que el cast crudo
/// `(WorkDayOfWeek)(int)fecha.DayOfWeek` funciona seis dias de cada siete. El domingo
/// devuelve 0, que NO es un valor valido del enum: la columna se persiste como int 1..7, asi
/// que no hay ni una fila en la base que pueda valer 0.
///
/// Y el resultado no es una excepcion, es un turno que "no existe": la consulta no matchea
/// nada y el empleado ve "Sin turno asignado para Domingo". Una marca legitima termina
/// clasificada como fuera de horario, pendiente de aprobacion, un dia a la semana.
///
/// Esa es la clase de bug que no se encuentra leyendo el codigo ni corriendo los tests un
/// martes. Por eso la conversion vive aca, en un solo lugar: estaba copiada a mano en tres
/// handlers, enterrada como private en un cuarto, y faltaba en los dos del /sync. Mientras
/// sea algo que cada handler escribe de nuevo, el proximo tiene las mismas chances de errarle.
/// </summary>
public static class DiaDeTrabajo
{
    /// <summary>
    /// El unico lugar donde se decide que el domingo de .NET (0) es el 7 del dominio.
    /// </summary>
    public static WorkDayOfWeek De(DayOfWeek dia) =>
        dia == DayOfWeek.Sunday
            ? WorkDayOfWeek.Sunday
            : (WorkDayOfWeek)(int)dia;

    public static WorkDayOfWeek De(DateOnly fecha) => De(fecha.DayOfWeek);

    public static WorkDayOfWeek De(DateTime fecha) => De(fecha.DayOfWeek);
}
