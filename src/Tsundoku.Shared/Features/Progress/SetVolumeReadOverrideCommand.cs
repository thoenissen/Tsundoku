using Tsundoku.Shared.Features.Sync;

namespace Tsundoku.Shared.Features.Progress;

/// <summary>
/// Sets, changes or removes the manual read state of a user for a volume
/// </summary>
/// <remarks>
/// <see cref="SyncCommand.EntityId"/> and <see cref="SyncCommand.BaseVersion"/> belong to the override, not to the volume, whose changes do
/// not affect the read state. Without an override, they are a new identifier and <c>0</c>.
/// </remarks>
public sealed record SetVolumeReadOverrideCommand : SyncCommand
{
    #region Properties

    /// <summary>
    /// Identifier of the user the read state belongs to, who has to be the one sending the command
    /// </summary>
    /// <remarks>
    /// The command names the user, so that it is never applied to another one who signs in on the same device before it is sent.
    /// </remarks>
    public required Guid UserId { get; init; }

    /// <summary>
    /// Identifier of the volume
    /// </summary>
    public required Guid VolumeId { get; init; }

    /// <summary>
    /// Whether the user has read the volume, or <see langword="null"/> to use the progress on AniList again
    /// </summary>
    /// <remarks>
    /// The value is required, so that a command without it is malformed instead of removing the override.
    /// </remarks>
    public required bool? IsRead { get; init; }

    #endregion // Properties
}