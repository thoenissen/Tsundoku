using Tsundoku.Shared.Features.Orders;

namespace Tsundoku.Client.Features.Orders;

/// <summary>
/// Builds the commands that create and change an order and its items
/// </summary>
/// <remarks>
/// Every change is based on the version of the entity the user has seen, so that the server recognizes a conflict.
/// </remarks>
public static class OrderCommands
{
    #region Methods

    /// <summary>
    /// Creates the command that creates an order with its items
    /// </summary>
    /// <param name="input">Valid input</param>
    /// <param name="items">Items with valid input, at least one</param>
    /// <param name="now">Current time</param>
    /// <returns>The command</returns>
    public static CreateOrderCommand Create(OrderInput input, IReadOnlyList<OrderDraftItem> items, DateTimeOffset now)
    {
        return new CreateOrderCommand
               {
                   EntityId = Guid.CreateVersion7(now),
                   BaseVersion = 0,
                   Shop = input.ParseShop() ?? string.Empty,
                   OrderDate = input.OrderDate ?? default,
                   Url = input.ParseUrl(),
                   OrderNumber = input.ParseOrderNumber(),
                   Items = items.Select((item, index) => new CreateOrderItem
                                                         {
                                                             Id = CreateItemId(now, index),
                                                             VolumeId = item.Volume.Id,
                                                             Price = item.Input.ParsePrice(),
                                                             ExpectedDeliveryDate = item.Input.ExpectedDeliveryDate
                                                         })
                                .ToList()
               };
    }

    /// <summary>
    /// Creates the command that replaces the values of an order
    /// </summary>
    /// <param name="order">Order in the version the user has seen</param>
    /// <param name="input">Valid input</param>
    /// <returns>The command</returns>
    public static UpdateOrderCommand Update(OrderDto order, OrderInput input)
    {
        return new UpdateOrderCommand
               {
                   EntityId = order.Id,
                   BaseVersion = order.Version,
                   Shop = input.ParseShop() ?? order.Shop,
                   OrderDate = input.OrderDate ?? order.OrderDate,
                   Url = input.ParseUrl(),
                   OrderNumber = input.ParseOrderNumber()
               };
    }

    /// <summary>
    /// Creates the command that deletes an order with its items
    /// </summary>
    /// <param name="order">Order in the version the user has seen</param>
    /// <returns>The command</returns>
    public static DeleteOrderCommand Delete(OrderDto order)
    {
        return new DeleteOrderCommand
               {
                   EntityId = order.Id,
                   BaseVersion = order.Version
               };
    }

    /// <summary>
    /// Creates the commands that add volumes to an order, one for each of them
    /// </summary>
    /// <param name="order">Order</param>
    /// <param name="items">Items with valid input</param>
    /// <param name="now">Current time</param>
    /// <returns>The commands</returns>
    public static IReadOnlyList<AddOrderItemCommand> AddItems(OrderDto order, IReadOnlyList<OrderDraftItem> items, DateTimeOffset now)
    {
        return items.Select((item, index) => new AddOrderItemCommand
                                             {
                                                 EntityId = CreateItemId(now, index),
                                                 BaseVersion = 0,
                                                 OrderId = order.Id,
                                                 VolumeId = item.Volume.Id,
                                                 Price = item.Input.ParsePrice(),
                                                 ExpectedDeliveryDate = item.Input.ExpectedDeliveryDate
                                             })
                    .ToList();
    }

    /// <summary>
    /// Creates the command that replaces the values of an order item
    /// </summary>
    /// <param name="item">Item in the version the user has seen</param>
    /// <param name="input">Valid input</param>
    /// <returns>The command</returns>
    public static UpdateOrderItemCommand UpdateItem(OrderItemDto item, OrderItemInput input)
    {
        return new UpdateOrderItemCommand
               {
                   EntityId = item.Id,
                   BaseVersion = item.Version,
                   Price = input.ParsePrice(),
                   ExpectedDeliveryDate = input.ExpectedDeliveryDate
               };
    }

    /// <summary>
    /// Creates the command that cancels an order item
    /// </summary>
    /// <param name="item">Item in the version the user has seen</param>
    /// <returns>The command</returns>
    public static CancelOrderItemCommand CancelItem(OrderItemDto item)
    {
        return new CancelOrderItemCommand
               {
                   EntityId = item.Id,
                   BaseVersion = item.Version
               };
    }

    /// <summary>
    /// Creates the identifier of a new order item
    /// </summary>
    /// <param name="now">Current time</param>
    /// <param name="index">Index among the items that are created together</param>
    /// <returns>The identifier</returns>
    /// <remarks>
    /// The items of an order are sorted by their identifiers, which only ascend if they are created in different milliseconds.
    /// </remarks>
    private static Guid CreateItemId(DateTimeOffset now, int index)
    {
        return Guid.CreateVersion7(now.AddMilliseconds(index));
    }

    #endregion // Methods
}