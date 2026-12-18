namespace CleanArchitecture.Application.Common.Interfaces;

public interface IAppLogger
{
    void LogInformation(string message, Type origin, params object[] args);
    void LogWarning(string message, Type origin, params object[] args);
    void LogError(Exception exception, string message, Type origin, params object[] args);
    void LogDebug(string message, Type origin); // ← Agregar esta línea
}
