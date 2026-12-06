namespace PScreenRecord.Infrastructure.Services;

using Microsoft.Extensions.Logging;

public class LoggingService : ILoggingService
{
    private readonly ILogger _logger;

    public LoggingService(ILoggerFactory loggerFactory)
    {
        _logger = loggerFactory.CreateLogger("PScreenRecord");
    }

    public void LogInformation(string message) => _logger.LogInformation(message);
    public void LogWarning(string message) => _logger.LogWarning(message);
    public void LogError(string message, Exception? ex = null) => _logger.LogError(ex, message);
    public void LogDebug(string message) => _logger.LogDebug(message);
}

public interface ILoggingService
{
    void LogInformation(string message);
    void LogWarning(string message);
    void LogError(string message, Exception? ex = null);
    void LogDebug(string message);
}
