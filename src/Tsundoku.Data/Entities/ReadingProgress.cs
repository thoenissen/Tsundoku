using Tsundoku.Shared.Features.Progress;

namespace Tsundoku.Data.Entities;

/// <summary>
/// Reading progress of a user for a medium on AniList
/// </summary>
/// <remarks>
/// Only media of the collection are stored. The progress refers to the medium instead of the <see cref="Series"/>, because a deleted series can be added again as a new one.
/// </remarks>
public class ReadingProgress : EntityBase
{
    #region Properties

    /// <summary>
    /// Identifier of the <see cref="AppUser"/>
    /// </summary>
    public required Guid UserId { get; set; }

    /// <summary>
    /// Identifier of the medium on AniList
    /// </summary>
    public required int AniListMediaId { get; set; }

    /// <summary>
    /// Number of volumes the user has read
    /// </summary>
    public int ProgressVolumes { get; set; }

    /// <summary>
    /// Number of chapters the user has read
    /// </summary>
    public int ProgressChapters { get; set; }

    /// <summary>
    /// Status on the list, or <see langword="null"/> if AniList returned none or an unknown one
    /// </summary>
    public ReadingListStatus? ListStatus { get; set; }

    /// <summary>
    /// Point in time of the synchronization that last changed the progress
    /// </summary>
    public DateTimeOffset SyncedAt { get; set; }

    #endregion // Properties
}