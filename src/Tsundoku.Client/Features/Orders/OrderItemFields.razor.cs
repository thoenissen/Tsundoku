using Microsoft.AspNetCore.Components;

namespace Tsundoku.Client.Features.Orders;

/// <summary>
/// Fields for the price and the expected delivery date of an order item, shared by the forms that create and edit one
/// </summary>
public partial class OrderItemFields
{
    #region Properties

    /// <summary>
    /// Values shown and changed by the fields
    /// </summary>
    [Parameter]
    [EditorRequired]
    public required OrderItemInput Input { get; set; }

    /// <summary>
    /// Start of the identifiers of the fields, which are unique on the page
    /// </summary>
    [Parameter]
    [EditorRequired]
    public required string IdPrefix { get; set; }

    /// <summary>
    /// Whether invalid values are reported
    /// </summary>
    [Parameter]
    public bool ShowErrors { get; set; }

    /// <summary>
    /// Raised after a value was changed
    /// </summary>
    [Parameter]
    public EventCallback OnChanged { get; set; }

    #endregion // Properties
}