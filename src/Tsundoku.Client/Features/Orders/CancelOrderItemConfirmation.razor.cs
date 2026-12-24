using Microsoft.AspNetCore.Components;

namespace Tsundoku.Client.Features.Orders;

/// <summary>
/// Asks for confirmation before an order item is cancelled, which cannot be undone
/// </summary>
public partial class CancelOrderItemConfirmation
{
    #region Properties

    /// <summary>
    /// Title of the volume whose item is cancelled
    /// </summary>
    [Parameter]
    [EditorRequired]
    public required string Title { get; set; }

    /// <summary>
    /// Whether commands are locked for a moment, so that a double tap does not trigger a button that has just appeared
    /// </summary>
    [Parameter]
    public bool IsLocked { get; set; }

    /// <summary>
    /// Raised when the user confirms the cancellation
    /// </summary>
    [Parameter]
    public EventCallback OnConfirmed { get; set; }

    /// <summary>
    /// Raised when the user keeps the item
    /// </summary>
    [Parameter]
    public EventCallback OnDismissed { get; set; }

    #endregion // Properties
}