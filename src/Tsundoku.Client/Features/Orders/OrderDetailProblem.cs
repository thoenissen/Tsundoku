namespace Tsundoku.Client.Features.Orders;

/// <summary>
/// Reason why a change on the page of an order did not succeed
/// </summary>
public enum OrderDetailProblem
{
    /// <summary>
    /// There is no problem
    /// </summary>
    None,

    /// <summary>
    /// The change was refused, for example because the item was delivered in the meantime
    /// </summary>
    NotSaved,

    /// <summary>
    /// At least one of the volumes to add was refused, for example because it was received in the meantime; the others are added
    /// </summary>
    ItemsNotAdded,

    /// <summary>
    /// The server did not answer, so it is not known whether the change is saved
    /// </summary>
    Unconfirmed
}