namespace Tsundoku.Shared.Features.Volumes;

/// <summary>
/// Derives whether a volume is pre-ordered, which is not a status of its own
/// </summary>
public static class VolumePreOrder
{
    #region Methods

    /// <summary>
    /// Checks whether a volume is ordered but not released yet
    /// </summary>
    /// <param name="status">Status of the volume</param>
    /// <param name="releaseDate">Release date, or <see langword="null"/> if it is unknown</param>
    /// <param name="today">Current date in the configured time zone</param>
    /// <returns><see langword="true"/> if the volume is ordered and released after <paramref name="today"/>; on the release date it is only ordered</returns>
    public static bool IsPreOrdered(VolumeStatus status, DateOnly? releaseDate, DateOnly today)
    {
        return status == VolumeStatus.Ordered
               && releaseDate > today;
    }

    #endregion // Methods
}