namespace Tsundoku.Server.Infrastructure.Database;

/// <summary>
/// Options of <see cref="DatabaseStartupRetry"/>
/// </summary>
public sealed class DatabaseStartupRetryOptions
{
    #region Properties

    /// <summary>
    /// Maximum time to wait for the database before the startup fails
    /// </summary>
    public TimeSpan MaxDuration { get; init; } = TimeSpan.FromSeconds(60);

    /// <summary>
    /// Delay before the first retry; it doubles with every further retry
    /// </summary>
    public TimeSpan InitialDelay { get; init; } = TimeSpan.FromSeconds(1);

    /// <summary>
    /// Upper limit of the delay between two attempts
    /// </summary>
    public TimeSpan MaxDelay { get; init; } = TimeSpan.FromSeconds(10);

    #endregion // Properties
}