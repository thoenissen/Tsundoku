using Tsundoku.Shared.Features.Orders;

namespace Tsundoku.Client.Features.Orders;

/// <summary>
/// Order with the values derived from its items
/// </summary>
public sealed record OrderOverviewEntry
{
    #region Properties

    /// <summary>
    /// Order
    /// </summary>
    public required OrderDto Order { get; init; }

    /// <summary>
    /// Number of items that are not cancelled
    /// </summary>
    public required int ItemCount { get; init; }

    /// <summary>
    /// Number of delivered items
    /// </summary>
    public required int DeliveredCount { get; init; }

    /// <summary>
    /// Number of cancelled items
    /// </summary>
    public required int CancelledCount { get; init; }

    /// <summary>
    /// Sum of the known prices of the items that are not cancelled, or <see langword="null"/> if there are such items but none has a price
    /// </summary>
    public required decimal? TotalPrice { get; init; }

    /// <summary>
    /// Whether the price of an item that is not cancelled is missing in <see cref="TotalPrice"/>
    /// </summary>
    public required bool HasMissingPrice { get; init; }

    /// <summary>
    /// Whether no delivery is outstanding, which also applies to an order without items
    /// </summary>
    public required bool IsCompleted { get; init; }

    #endregion // Properties
}