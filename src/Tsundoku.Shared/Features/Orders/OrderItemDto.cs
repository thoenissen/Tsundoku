using Tsundoku.Shared.Features.Sync;

namespace Tsundoku.Shared.Features.Orders;

/// <summary>
/// Volume contained in an order
/// </summary>
public sealed record OrderItemDto : SyncEntityDto
{
    #region Properties

    /// <summary>
    /// Identifier of the order the item belongs to
    /// </summary>
    public required Guid OrderId { get; init; }

    /// <summary>
    /// Identifier of the ordered volume
    /// </summary>
    public required Guid VolumeId { get; init; }

    /// <summary>
    /// Price in EUR, or <see langword="null"/> if it is unknown
    /// </summary>
    public decimal? Price { get; init; }

    /// <summary>
    /// Expected delivery date, or <see langword="null"/> if it is unknown
    /// </summary>
    public DateOnly? ExpectedDeliveryDate { get; init; }

    /// <summary>
    /// Whether the item is cancelled
    /// </summary>
    public bool IsCancelled { get; init; }

    /// <summary>
    /// Point in time at which the volume was delivered, or <see langword="null"/> if the item is not delivered
    /// </summary>
    public DateTimeOffset? DeliveredAt { get; init; }

    #endregion // Properties
}