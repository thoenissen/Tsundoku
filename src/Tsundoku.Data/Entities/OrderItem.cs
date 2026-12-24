namespace Tsundoku.Data.Entities;

/// <summary>
/// Volume contained in an order
/// </summary>
public class OrderItem : EntityBase
{
    #region Properties

    /// <summary>
    /// Identifier of the <see cref="Order"/> the item belongs to
    /// </summary>
    public required Guid OrderId { get; set; }

    /// <summary>
    /// Identifier of the ordered <see cref="Volume"/>
    /// </summary>
    public required Guid VolumeId { get; set; }

    /// <summary>
    /// Price in EUR, or <see langword="null"/> if it is unknown
    /// </summary>
    public decimal? Price { get; set; }

    /// <summary>
    /// Expected delivery date, or <see langword="null"/> if it is unknown
    /// </summary>
    public DateOnly? ExpectedDeliveryDate { get; set; }

    /// <summary>
    /// Whether the item is cancelled
    /// </summary>
    public bool IsCancelled { get; set; }

    /// <summary>
    /// Point in time at which the volume was delivered, or <see langword="null"/> if the item is not delivered
    /// </summary>
    public DateTimeOffset? DeliveredAt { get; set; }

    #endregion // Properties
}