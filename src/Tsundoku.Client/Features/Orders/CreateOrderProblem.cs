namespace Tsundoku.Client.Features.Orders;

/// <summary>
/// Reason why an order could not be created
/// </summary>
public enum CreateOrderProblem
{
    /// <summary>
    /// There is no problem
    /// </summary>
    None,

    /// <summary>
    /// The order was refused, for example because a volume was received in the meantime
    /// </summary>
    NotCreated,

    /// <summary>
    /// The server did not answer, so it is not known whether the order is saved
    /// </summary>
    Unconfirmed
}