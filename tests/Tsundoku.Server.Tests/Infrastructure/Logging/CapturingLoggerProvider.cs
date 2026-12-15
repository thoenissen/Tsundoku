using System.Collections.Concurrent;

using Microsoft.Extensions.Logging;

namespace Tsundoku.Server.Tests.Infrastructure.Logging;

/// <summary>
/// Records the log entries of the server under test
/// </summary>
public sealed class CapturingLoggerProvider : ILoggerProvider
{
    #region Fields

    /// <summary>
    /// Recorded entries
    /// </summary>
    private readonly ConcurrentQueue<CapturedLogEntry> _entries = new();

    #endregion // Fields

    #region Properties

    /// <summary>
    /// Recorded entries in the order they were written
    /// </summary>
    public IReadOnlyCollection<CapturedLogEntry> Entries => _entries.ToArray();

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Records an entry
    /// </summary>
    /// <param name="entry">Entry</param>
    public void Add(CapturedLogEntry entry)
    {
        _entries.Enqueue(entry);
    }

    #endregion // Methods

    #region ILoggerProvider

    /// <inheritdoc/>
    public ILogger CreateLogger(string categoryName)
    {
        return new CapturingLogger(categoryName, this);
    }

    #endregion // ILoggerProvider

    #region IDisposable

    /// <inheritdoc/>
    public void Dispose()
    {
    }

    #endregion // IDisposable
}