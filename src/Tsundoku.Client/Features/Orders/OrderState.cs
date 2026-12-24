namespace Tsundoku.Client.Features.Orders;

/// <summary>
/// State of an order, which is derived from its items
/// </summary>
public enum OrderState
{
    /// <summary>
    /// At least one item is neither delivered nor cancelled
    /// </summary>
    Open,

    /// <summary>
    /// All items are delivered or cancelled
    /// </summary>
    Completed
}