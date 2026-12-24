using Tsundoku.Shared.Features.Sync;

namespace Tsundoku.Shared.Features.Orders;

/// <summary>
/// Command carrying all editable values of an order item
/// </summary>
public abstract record OrderItemDataCommand : SyncCommand
{
    #region Properties

    /// <summary>
    /// Price in EUR, or <see langword="null"/> if it is unknown
    /// </summary>
    public decimal? Price { get; init; }

    /// <summary>
    /// Expected delivery date, or <see langword="null"/> if it is unknown
    /// </summary>
    public DateOnly? ExpectedDeliveryDate { get; init; }

    #endregion // Properties
}