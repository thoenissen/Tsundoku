using Tsundoku.Shared.Features.Sync;

namespace Tsundoku.Shared.Features.Progress;

/// <summary>
/// Reading progress of a user for a medium on AniList
/// </summary>
public sealed record ReadingProgressDto : SyncEntityDto
{
    #region Properties

    /// <summary>
    /// Identifier of the user
    /// </summary>
    public required Guid UserId { get; init; }

    /// <summary>
    /// Identifier of the medium on AniList, which links the progress to a series
    /// </summary>
    public required int AniListMediaId { get; init; }

    /// <summary>
    /// Number of volumes the user has read
    /// </summary>
    public required int ProgressVolumes { get; init; }

    /// <summary>
    /// Number of chapters the user has read
    /// </summary>
    public required int ProgressChapters { get; init; }

    /// <summary>
    /// Status on the list, or <see langword="null"/> if AniList returned none or an unknown one
    /// </summary>
    public ReadingListStatus? ListStatus { get; init; }

    #endregion // Properties
}