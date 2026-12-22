using Tsundoku.Shared.Features.Sync;

namespace Tsundoku.Client.Features.Sync;

/// <summary>
/// Dispatched command whose effect is not yet part of the confirmed entities
/// </summary>
public sealed class PendingCommand
{
    #region Properties

    /// <summary>
    /// Command
    /// </summary>
    public required SyncCommand Command { get; init; }

    /// <summary>
    /// Point in time at which the command was dispatched
    /// </summary>
    public required DateTimeOffset DispatchedAt { get; init; }

    /// <summary>
    /// Whether the server has applied the command, so the next pull returns its effect
    /// </summary>
    public bool IsAcknowledged { get; set; }

    #endregion // Properties
}