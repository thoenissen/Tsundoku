using Tsundoku.Server.Features.AniList.Protocol;
using Tsundoku.Shared.Features.Progress;

namespace Tsundoku.Server.Features.AniList;

/// <summary>
/// Maps list entries of AniList to the terms of Tsundoku
/// </summary>
internal static class AniListListEntryMapper
{
    #region Methods

    /// <summary>
    /// Maps a list entry
    /// </summary>
    /// <param name="entry">Entry returned by AniList</param>
    /// <returns>The mapped entry, whose missing progress counts as 0</returns>
    public static AniListListEntry Map(AniListMediaListEntry entry)
    {
        return new AniListListEntry
               {
                   MediaId = entry.MediaId,
                   ProgressVolumes = entry.ProgressVolumes ?? 0,
                   ProgressChapters = entry.Progress ?? 0,
                   Status = MapStatus(entry.Status)
               };
    }

    /// <summary>
    /// Maps the status of a list entry
    /// </summary>
    /// <param name="status">Value of the AniList enum <c>MediaListStatus</c></param>
    /// <returns>The status, or <see langword="null"/> if it is missing or unknown</returns>
    private static ReadingListStatus? MapStatus(string? status)
    {
        return status switch
               {
                   "CURRENT" => ReadingListStatus.Current,
                   "PLANNING" => ReadingListStatus.Planning,
                   "COMPLETED" => ReadingListStatus.Completed,
                   "DROPPED" => ReadingListStatus.Dropped,
                   "PAUSED" => ReadingListStatus.Paused,
                   "REPEATING" => ReadingListStatus.Repeating,
                   _ => null
               };
    }

    #endregion // Methods
}