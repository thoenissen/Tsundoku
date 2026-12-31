using Microsoft.AspNetCore.Components;

using Tsundoku.Shared.Features.Orders;

namespace Tsundoku.Client.Features.Orders;

/// <summary>
/// Asks for confirmation before an order is deleted, which cannot be undone
/// </summary>
public partial class DeleteOrderConfirmation
{
    #region Properties

    /// <summary>
    /// Order to delete
    /// </summary>
    [Parameter]
    [EditorRequired]
    public required OrderDto Order { get; set; }

    /// <summary>
    /// Whether commands are locked for a moment, so that a double tap does not trigger a button that has just appeared
    /// </summary>
    [Parameter]
    public bool IsLocked { get; set; }

    /// <summary>
    /// Raised when the user confirms the deletion
    /// </summary>
    [Parameter]
    public EventCallback OnConfirmed { get; set; }

    /// <summary>
    /// Raised when the user keeps the order
    /// </summary>
    [Parameter]
    public EventCallback OnCancelled { get; set; }

    #endregion // Properties
}