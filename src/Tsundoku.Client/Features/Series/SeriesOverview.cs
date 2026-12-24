using Tsundoku.Client.Features.Sync;
using Tsundoku.Shared.Features.Orders;
using Tsundoku.Shared.Features.Series;
using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Client.Features.Series;

/// <summary>
/// Aggregates the collection for the overview
/// </summary>
public static class SeriesOverview
{
    #region Methods

    /// <summary>
    /// Creates the entries of all series
    /// </summary>
    /// <param name="store">Store holding the collection</param>
    /// <returns>The entries sorted by the title of the series</returns>
    /// <remarks>
    /// Every list query of the store reads all entities of its type, so the editions, volumes and order items are read once and grouped here.
    /// </remarks>
    public static IReadOnlyList<SeriesOverviewEntry> Create(CollectionStore store)
    {
        var editions = store.GetEditions().ToLookup(edition => edition.SeriesId);
        var volumes = store.GetVolumes().ToLookup(volume => volume.EditionId);
        var openOrderVolumeIds = store.GetOrderItems()
                                      .Where(item => OrderItemRules.IsOpen(item.IsCancelled, item.DeliveredAt))
                                      .Select(item => item.VolumeId)
                                      .ToHashSet();

        return store.GetSeries()
                    .OrderBy(series => series.TitleRomaji, StringComparer.CurrentCultureIgnoreCase)
                    .ThenBy(series => series.Id)
                    .Select(series => new SeriesOverviewEntry
                                      {
                                          Series = series,
                                          Languages = editions[series.Id].GroupBy(edition => edition.Language)
                                                                         .OrderBy(group => group.Key)
                                                                         .Select(group => CountVolumes(group.Key, group.SelectMany(edition => volumes[edition.Id]).ToList(), openOrderVolumeIds))
                                                                         .ToList()
                                      })
                    .ToList();
    }

    /// <summary>
    /// Counts the volumes of a language
    /// </summary>
    /// <param name="language">Language</param>
    /// <param name="volumes">Volumes of all editions in this language</param>
    /// <param name="openOrderVolumeIds">Identifiers of the volumes with an open order item</param>
    /// <returns>The counts</returns>
    private static SeriesLanguageVolumes CountVolumes(EditionLanguage language, IReadOnlyList<VolumeDto> volumes, HashSet<Guid> openOrderVolumeIds)
    {
        return new SeriesLanguageVolumes
               {
                   Language = language,
                   Received = volumes.Count(volume => volume.Status == VolumeStatus.Received),
                   Missing = volumes.Count(volume => volume.Status is VolumeStatus.NotOwned or VolumeStatus.Wishlist),
                   Total = volumes.Count,
                   WithOpenOrder = volumes.Count(volume => openOrderVolumeIds.Contains(volume.Id))
               };
    }

    #endregion // Methods
}