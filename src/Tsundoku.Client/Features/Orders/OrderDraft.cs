using System.Globalization;

using Tsundoku.Client.Features.Sync;
using Tsundoku.Shared.Features.Orders;

namespace Tsundoku.Client.Features.Orders;

/// <summary>
/// Order that is not created yet, with its volumes in the order in which they were added
/// </summary>
public sealed class OrderDraft
{
    #region Fields

    /// <summary>
    /// Chosen volumes
    /// </summary>
    private readonly OrderItemsDraft _itemsDraft = new();

    #endregion // Fields

    #region Properties

    /// <summary>
    /// Entered values of the order
    /// </summary>
    public required OrderInput Input { get; init; }

    /// <summary>
    /// Chosen volumes, each of them once
    /// </summary>
    public IReadOnlyList<OrderDraftItem> Items => _itemsDraft.Items;

    /// <summary>
    /// Number of volumes of the initial selection that were left out, because they are already received
    /// </summary>
    public int ReceivedCount { get; private set; }

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Creates a draft with the volumes selected on another page
    /// </summary>
    /// <param name="store">Store holding the collection, which has to be loaded</param>
    /// <param name="volumeIds">Identifiers of the selected volumes; unknown ones are ignored</param>
    /// <param name="today">Current date</param>
    /// <param name="culture">Culture deciding about the decimal separator</param>
    /// <returns>The draft</returns>
    public static OrderDraft Create(CollectionStore store, IReadOnlyList<Guid> volumeIds, DateOnly today, CultureInfo culture)
    {
        var draft = new OrderDraft
                    {
                        Input = new OrderInput
                                {
                                    OrderDate = today
                                }
                    };

        foreach (var volumeId in volumeIds)
        {
            if (store.FindVolume(volumeId) is { } volume && OrderItemRules.CanBeOrdered(volume.Status) == false)
            {
                draft.ReceivedCount++;
            }
            else
            {
                draft.Add(store, volumeId, today, culture);
            }
        }

        return draft;
    }

    /// <summary>
    /// Adds a volume, unless it is already part of the draft, cannot be ordered or is unknown
    /// </summary>
    /// <param name="store">Store holding the collection</param>
    /// <param name="volumeId">Identifier of the volume</param>
    /// <param name="today">Current date</param>
    /// <param name="culture">Culture deciding about the decimal separator</param>
    public void Add(CollectionStore store, Guid volumeId, DateOnly today, CultureInfo culture)
    {
        _itemsDraft.Add(store, volumeId, today, culture);
    }

    /// <summary>
    /// Removes a volume
    /// </summary>
    /// <param name="volumeId">Identifier of the volume</param>
    /// <returns><see langword="true"/> if the volume was part of the draft</returns>
    public bool Remove(Guid volumeId)
    {
        return _itemsDraft.Remove(volumeId);
    }

    /// <summary>
    /// Checks whether the order can be created
    /// </summary>
    /// <param name="store">Store holding the current volumes</param>
    /// <returns><see langword="true"/> if all values are valid and there is at least one volume and all of them can be ordered</returns>
    public bool IsValid(CollectionStore store)
    {
        return Input.IsValid
               && _itemsDraft.IsValid(store);
    }

    #endregion // Methods
}