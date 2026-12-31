using Tsundoku.Shared.Features.Progress;

namespace Tsundoku.Server.Features.AniList;

/// <summary>
/// Entry of the manga list of an AniList account
/// </summary>
public sealed class AniListListEntry
{
    #region Properties

    /// <summary>
    /// Identifier of the medium on AniList
    /// </summary>
    public required int MediaId { get; init; }

    /// <summary>
    /// Number of volumes read
    /// </summary>
    public required int ProgressVolumes { get; init; }

    /// <summary>
    /// Number of chapters read
    /// </summary>
    public required int ProgressChapters { get; init; }

    /// <summary>
    /// Status on the list, or <see langword="null"/> if it is missing or unknown
    /// </summary>
    public ReadingListStatus? Status { get; init; }

    #endregion // Properties
}