using CleanArchitecture.Application.Common.Interfaces;
using Microsoft.Extensions.Logging;

namespace CleanArchitecture.Infrastructure.Services.Logger;

public class AppLogger : IAppLogger
{
    private readonly ILogger<AppLogger> _logger;

    public AppLogger(ILogger<AppLogger> logger)
    {
        _logger = logger;
    }

    public void LogInformation(string message, Type origin, params object[] args)
    {
        _logger.LogInformation($"[{origin?.Name}] " + message, args);
    }

    public void LogWarning(string message, Type origin, params object[] args)
    {
        _logger.LogWarning($"[{origin?.Name}] " + message, args);
    }

    public void LogError(Exception exception, string message, Type origin, params object[] args)
    {
        _logger.LogError(exception, $"[{origin?.Name}] " + message, args);
    }

    public void LogDebug(string message, Type origin) // ← Agregar este método
    {
        _logger.LogDebug($"[{origin?.Name}] " + message);
    }
}
