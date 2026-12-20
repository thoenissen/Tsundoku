using Microsoft.Extensions.Logging;

namespace Tsundoku.Server.Tests.Infrastructure.Logging;

/// <summary>
/// Log entry written by the server under test
/// </summary>
public sealed class CapturedLogEntry
{
    #region Properties

    /// <summary>
    /// Category of the logger
    /// </summary>
    public required string Category { get; init; }

    /// <summary>
    /// Level of the entry
    /// </summary>
    public required LogLevel Level { get; init; }

    /// <summary>
    /// Formatted message
    /// </summary>
    public required string Message { get; init; }

    /// <summary>
    /// Structured properties of the message
    /// </summary>
    public required IReadOnlyDictionary<string, object?> Properties { get; init; }

    /// <summary>
    /// Exception of the entry
    /// </summary>
    public Exception? Exception { get; init; }

    #endregion // Properties
}