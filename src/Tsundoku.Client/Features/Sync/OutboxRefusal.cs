using Tsundoku.Shared.Features.Sync;

namespace Tsundoku.Client.Features.Sync;

/// <summary>
/// Change that was not saved and about which the user has to be told
/// </summary>
public sealed record OutboxRefusal
{
    #region Properties

    /// <summary>
    /// Identifier of the command
    /// </summary>
    public required Guid CommandId { get; init; }

    /// <summary>
    /// Command, or <see langword="null"/> if the stored one cannot be read
    /// </summary>
    public required SyncCommand? Command { get; init; }

    /// <summary>
    /// Reason of the refusal
    /// </summary>
    public required OutboxRefusalReason Reason { get; init; }

    #endregion // Properties
}