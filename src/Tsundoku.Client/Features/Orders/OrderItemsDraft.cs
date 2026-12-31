using System.Globalization;

using Tsundoku.Client.Features.Sync;
using Tsundoku.Shared.Features.Orders;

namespace Tsundoku.Client.Features.Orders;

/// <summary>
/// Volumes chosen for a new or an existing order, in the order in which they were added
/// </summary>
public sealed class OrderItemsDraft
{
    #region Fields

    /// <summary>
    /// Chosen volumes
    /// </summary>
    private readonly List<OrderDraftItem> _items = [];

    #endregion // Fields

    #region Properties

    /// <summary>
    /// Chosen volumes, each of them once
    /// </summary>
    public IReadOnlyList<OrderDraftItem> Items => _items;

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Adds a volume, unless it is already part of the draft, cannot be ordered or is unknown
    /// </summary>
    /// <param name="store">Store holding the collection</param>
    /// <param name="volumeId">Identifier of the volume</param>
    /// <param name="today">Current date</param>
    /// <param name="culture">Culture deciding about the decimal separator</param>
    public void Add(CollectionStore store, Guid volumeId, DateOnly today, CultureInfo culture)
    {
        if (_items.Exists(item => item.Volume.Id == volumeId)
            || store.FindVolume(volumeId) is not { } volume
            || OrderItemRules.CanBeOrdered(volume.Status) == false
            || store.FindEdition(volume.EditionId) is not { } edition
            || store.FindSeries(edition.SeriesId) is not { } series)
        {
            return;
        }

        _items.Add(new OrderDraftItem
                   {
                       Volume = volume,
                       Edition = edition,
                       Series = series,
                       Input = OrderItemInput.FromVolume(volume, today, culture)
                   });
    }

    /// <summary>
    /// Removes a volume
    /// </summary>
    /// <param name="volumeId">Identifier of the volume</param>
    /// <returns><see langword="true"/> if the volume was part of the draft</returns>
    public bool Remove(Guid volumeId)
    {
        return _items.RemoveAll(item => item.Volume.Id == volumeId) > 0;
    }

    /// <summary>
    /// Checks whether the volumes can be ordered
    /// </summary>
    /// <param name="store">Store holding the current volumes</param>
    /// <returns><see langword="true"/> if there is at least one volume, all prices are valid and all volumes can be ordered</returns>
    public bool IsValid(CollectionStore store)
    {
        return _items.Count > 0
               && _items.TrueForAll(item => item.Input.IsPriceValid && item.IsAvailable(store));
    }

    #endregion // Methods
}