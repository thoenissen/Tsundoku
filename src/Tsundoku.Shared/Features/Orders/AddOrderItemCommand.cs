using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Shared.Features.Orders;

/// <summary>
/// Adds a volume to an existing order and sets it to <see cref="VolumeStatus.Ordered"/>
/// </summary>
public sealed record AddOrderItemCommand : OrderItemDataCommand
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

    #endregion // Properties
}