namespace CleanArchitecture.Domain.Enums;

public enum LogLevel
{
    Info = 0,        // Operaciones normales exitosas
    Warning = 1,     // Algo sospechoso pero no crítico
    Error = 2,       // Operación falló pero se manejó
    Critical = 3     // Error grave, requiere atención inmediata
}
