using Microsoft.AspNetCore.Components;

namespace Tsundoku.Client.Features.Orders;

/// <summary>
/// Fields for the values of an order, shared by the forms that create and edit one
/// </summary>
public partial class OrderFields
{
    #region Properties

    /// <summary>
    /// Values shown and changed by the fields
    /// </summary>
    [Parameter]
    [EditorRequired]
    public required OrderInput Input { get; set; }

    /// <summary>
    /// Whether invalid values are reported
    /// </summary>
    [Parameter]
    public bool ShowErrors { get; set; }

    /// <summary>
    /// Shops suggested for the order, or <see langword="null"/> to suggest none
    /// </summary>
    [Parameter]
    public IReadOnlyList<string>? Shops { get; set; }

    /// <summary>
    /// Raised after a value was changed
    /// </summary>
    [Parameter]
    public EventCallback OnChanged { get; set; }

    #endregion // Properties
}