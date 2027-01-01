using Tsundoku.Client.Features.Sync;
using Tsundoku.Shared.Features.Series;
using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Client.Features.Scan;

/// <summary>
/// Selects the missing volumes of a series
/// </summary>
public static class MissingVolumes
{
    #region Methods

    /// <summary>
    /// Gets the missing volumes of the series an edition belongs to
    /// </summary>
    /// <param name="store">Store holding the collection</param>
    /// <param name="scanned">Edition of the scanned volume, which comes first</param>
    /// <returns>The editions with missing volumes, each with these volumes ordered by their number</returns>
    /// <remarks>
    /// Every list query of the store reads all volumes, so they are read once and grouped here.
    /// </remarks>
    public static IReadOnlyList<(EditionDto Edition, IReadOnlyList<VolumeDto> Volumes)> Create(CollectionStore store, EditionDto scanned)
    {
        var volumes = store.GetVolumes()
                           .Where(volume => volume.Status is VolumeStatus.NotOwned or VolumeStatus.Wishlist)
                           .OrderBy(volume => volume.Number)
                           .ThenBy(volume => volume.Id)
                           .ToLookup(volume => volume.EditionId);

        return store.GetEditions(scanned.SeriesId)
                    .Where(edition => volumes.Contains(edition.Id))
                    .OrderByDescending(edition => edition.Id == scanned.Id)
                    .Select(edition => (edition, (IReadOnlyList<VolumeDto>)volumes[edition.Id].ToList()))
                    .ToList();
    }

    #endregion // Methods
}