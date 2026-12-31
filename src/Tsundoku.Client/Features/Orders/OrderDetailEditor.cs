namespace Tsundoku.Client.Features.Orders;

/// <summary>
/// Forms of the page of an order, of which at most one is open
/// </summary>
public enum OrderDetailEditor
{
    /// <summary>
    /// No form is open
    /// </summary>
    None,

    /// <summary>
    /// Form that changes the values of the order
    /// </summary>
    EditOrder,

    /// <summary>
    /// Form that adds volumes to the order
    /// </summary>
    AddItems,

    /// <summary>
    /// Confirmation of the deletion of the order
    /// </summary>
    DeleteOrder,

    /// <summary>
    /// Form that changes the values of an item
    /// </summary>
    EditItem,

    /// <summary>
    /// Confirmation of the cancellation of an item
    /// </summary>
    CancelItem
}