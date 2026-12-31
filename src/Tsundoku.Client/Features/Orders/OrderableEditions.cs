using Tsundoku.Client.Features.Sync;
using Tsundoku.Shared.Features.Orders;

namespace Tsundoku.Client.Features.Orders;

/// <summary>
/// Finds the editions of the collection with volumes that can be ordered
/// </summary>
public static class OrderableEditions
{
    #region Methods

    /// <summary>
    /// Creates the entries of all editions with at least one volume that can be ordered
    /// </summary>
    /// <param name="store">Store holding the collection</param>
    /// <returns>The entries sorted by the title of the series and the creation of the edition</returns>
    /// <remarks>
    /// Every list query of the store reads all entities of its type, so the editions and volumes are read once and grouped here.
    /// </remarks>
    public static IReadOnlyList<OrderableEdition> Create(CollectionStore store)
    {
        var editions = store.GetEditions().ToLookup(edition => edition.SeriesId);
        var volumes = store.GetVolumes()
                           .Where(volume => OrderItemRules.CanBeOrdered(volume.Status))
                           .ToLookup(volume => volume.EditionId);

        return store.GetSeries()
                    .OrderBy(series => series.TitleRomaji, StringComparer.CurrentCultureIgnoreCase)
                    .ThenBy(series => series.Id)
                    .SelectMany(series => editions[series.Id].Where(edition => volumes.Contains(edition.Id))
                                                             .OrderBy(edition => edition.Id)
                                                             .Select(edition => new OrderableEdition
                                                                                {
                                                                                    Series = series,
                                                                                    Edition = edition,
                                                                                    Volumes = volumes[edition.Id].OrderBy(volume => volume.Number)
                                                                                                                 .ThenBy(volume => volume.Id)
                                                                                                                 .ToList()
                                                                                }))
                    .ToList();
    }

    #endregion // Methods
}