using Tsundoku.Shared.Features.Sync;

namespace Tsundoku.Shared.Features.Progress;

/// <summary>
/// Read state of a volume a user has set manually, which takes precedence over the progress on AniList
/// </summary>
public sealed record VolumeReadOverrideDto : SyncEntityDto
{
    #region Properties

    /// <summary>
    /// Identifier of the user
    /// </summary>
    public required Guid UserId { get; init; }

    /// <summary>
    /// Identifier of the volume
    /// </summary>
    public required Guid VolumeId { get; init; }

    /// <summary>
    /// Whether the user has read the volume
    /// </summary>
    public required bool IsRead { get; init; }

    #endregion // Properties
}