using Tsundoku.Client.Features.Covers;

namespace Tsundoku.Client.Features.Sync;

/// <summary>
/// Record of the outbox on the device: a command that waits for an answer, or one that was refused
/// </summary>
/// <remarks>
/// A later version of the app has to read the records of earlier ones, so a new property must be optional.
/// </remarks>
public sealed class StoredCommand
{
    #region Properties

    /// <summary>
    /// Identifier of the command
    /// </summary>
    public required Guid CommandId { get; init; }

    /// <summary>
    /// Command as JSON with its type
    /// </summary>
    /// <remarks>
    /// It is a text, so that one command that cannot be read does not make the other records unreadable.
    /// </remarks>
    public required string Command { get; init; }

    /// <summary>
    /// Point in time at which the command was dispatched
    /// </summary>
    public required DateTimeOffset DispatchedAt { get; init; }

    /// <summary>
    /// Image that has to be uploaded before the command is sent, or <see langword="null"/> if there is none or it is already uploaded
    /// </summary>
    public CoverUpload? Cover { get; init; }

    /// <summary>
    /// Name of the <see cref="OutboxRefusalReason"/>, or <see langword="null"/> if the command was not refused
    /// </summary>
    public string? Refusal { get; init; }

    #endregion // Properties
}