namespace Tsundoku.Shared.Features.Progress;

/// <summary>
/// Derives the read state of a volume from the reading progress on AniList and the manual override of a user
/// </summary>
public static class ReadStateResolver
{
    #region Methods

    /// <summary>
    /// Derives the read state of a volume for one user
    /// </summary>
    /// <param name="volumeNumber">Number of the volume</param>
    /// <param name="progress">Progress of the user for the series of the volume, or <see langword="null"/> if there is none</param>
    /// <param name="readOverride">Override of the user for the volume, or <see langword="null"/> if there is none</param>
    /// <returns>The read state according to the first matching rule</returns>
    public static ReadState Resolve(decimal volumeNumber, ReadingProgressDto? progress, VolumeReadOverrideDto? readOverride)
    {
        if (readOverride != null)
        {
            return readOverride.IsRead
                       ? ReadState.Read
                       : ReadState.Unread;
        }

        if (progress == null)
        {
            return ReadState.Unread;
        }

        // A user who reads a series again has read all of it before.
        if (progress.ListStatus is ReadingListStatus.Completed or ReadingListStatus.Repeating)
        {
            return ReadState.Read;
        }

        // Without the first condition, volume 0 would be read before the user has started the series.
        if (progress.ProgressVolumes >= 1 && volumeNumber <= progress.ProgressVolumes)
        {
            return ReadState.Read;
        }

        return progress.ListStatus == ReadingListStatus.Current && volumeNumber == progress.ProgressVolumes + 1
                   ? ReadState.CurrentlyReading
                   : ReadState.Unread;
    }

    #endregion // Methods
}