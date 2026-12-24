using System.Globalization;

using Microsoft.AspNetCore.Components;

using Tsundoku.Shared.Features.Orders;
using Tsundoku.Shared.Features.Sync;

namespace Tsundoku.Client.Features.Orders;

/// <summary>
/// Form that changes the price and the expected delivery date of an order item
/// </summary>
public partial class OrderItemForm
{
    #region Fields

    /// <summary>
    /// Item in the version with which the form was opened, or <see langword="null"/> before the initialization
    /// </summary>
    /// <remarks>
    /// An update replaces all values. It is therefore based on the version whose values the user has seen, so that the server recognizes
    /// a conflict with a change another user has made in the meantime.
    /// </remarks>
    private OrderItemDto? _item;

    /// <summary>
    /// Entered values
    /// </summary>
    private OrderItemInput _input = new();

    /// <summary>
    /// Whether the errors of the entered values are shown
    /// </summary>
    private bool _isValidated;

    #endregion // Fields

    #region Properties

    /// <summary>
    /// Item to change; later changes of the parameter have no effect
    /// </summary>
    [Parameter]
    [EditorRequired]
    public required OrderItemDto Item { get; set; }

    /// <summary>
    /// Whether commands are locked for a moment, so that a double tap does not trigger a button that has just appeared
    /// </summary>
    [Parameter]
    public bool IsLocked { get; set; }

    /// <summary>
    /// Raised with the commands that save the entered values
    /// </summary>
    [Parameter]
    public EventCallback<IReadOnlyList<SyncCommand>> OnSubmitted { get; set; }

    /// <summary>
    /// Raised when the user closes the form without a change
    /// </summary>
    [Parameter]
    public EventCallback OnCancelled { get; set; }

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Checks the entered values and submits the command that saves them
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task SubmitAsync()
    {
        _isValidated = true;

        if (_item != null && _input.IsPriceValid)
        {
            await OnSubmitted.InvokeAsync([OrderCommands.UpdateItem(_item, _input)]);
        }
    }

    #endregion // Methods

    #region ComponentBase

    /// <inheritdoc/>
    protected override void OnInitialized()
    {
        _item = Item;
        _input = OrderItemInput.FromItem(Item, CultureInfo.CurrentCulture);
    }

    #endregion // ComponentBase
}