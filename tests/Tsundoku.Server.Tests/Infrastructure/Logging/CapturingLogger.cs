using Microsoft.Extensions.Logging;

namespace Tsundoku.Server.Tests.Infrastructure.Logging;

/// <summary>
/// Logger recording its entries in a <see cref="CapturingLoggerProvider"/>
/// </summary>
public sealed class CapturingLogger : ILogger
{
    #region Fields

    /// <summary>
    /// Category of the logger
    /// </summary>
    private readonly string _category;

    /// <summary>
    /// Provider recording the entries
    /// </summary>
    private readonly CapturingLoggerProvider _provider;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="CapturingLogger"/> class
    /// </summary>
    /// <param name="category">Category of the logger</param>
    /// <param name="provider">Provider recording the entries</param>
    public CapturingLogger(string category, CapturingLoggerProvider provider)
    {
        _category = category;
        _provider = provider;
    }

    #endregion // Constructor

    #region ILogger

    /// <inheritdoc/>
    public IDisposable? BeginScope<TState>(TState state)
        where TState : notnull
    {
        return null;
    }

    /// <inheritdoc/>
    public bool IsEnabled(LogLevel logLevel)
    {
        return logLevel != LogLevel.None;
    }

    /// <inheritdoc/>
    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
        var properties = new Dictionary<string, object?>(StringComparer.Ordinal);

        if (state is IEnumerable<KeyValuePair<string, object?>> values)
        {
            foreach (var (key, value) in values)
            {
                properties[key] = value;
            }
        }

        _provider.Add(new CapturedLogEntry
                      {
                          Category = _category,
                          Level = logLevel,
                          Message = formatter(state, exception),
                          Properties = properties,
                          Exception = exception
                      });
    }

    #endregion // ILogger
}