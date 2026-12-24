namespace Tsundoku.Client.Features.Orders;

/// <summary>
/// Filter of the list of orders, which is kept until the application is reloaded or closed
/// </summary>
public sealed class OrderFilter
{
    #region Properties

    /// <summary>
    /// State of the orders, or <see langword="null"/> for all orders
    /// </summary>
    public OrderState? State { get; set; } = OrderState.Open;

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Checks whether an order has the selected state
    /// </summary>
    /// <param name="entry">Entry of the order</param>
    /// <returns><see langword="true"/> if the order matches</returns>
    public bool Matches(OrderOverviewEntry entry)
    {
        return State == null
               || entry.IsCompleted == (State == OrderState.Completed);
    }

    #endregion // Methods
}