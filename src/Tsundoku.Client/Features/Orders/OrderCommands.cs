using Tsundoku.Shared.Features.Orders;

namespace Tsundoku.Client.Features.Orders;

/// <summary>
/// Builds the commands that change an order and its items
/// </summary>
/// <remarks>
/// Every command is based on the version of the entity the user has seen, so that the server recognizes a conflict.
/// </remarks>
public static class OrderCommands
{
    #region Methods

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

    #endregion // Methods
}