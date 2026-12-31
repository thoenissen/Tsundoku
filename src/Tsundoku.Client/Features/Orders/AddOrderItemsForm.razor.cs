using Microsoft.AspNetCore.Components;

namespace Tsundoku.Client.Features.Orders;

/// <summary>
/// Lets the user choose volumes for an existing order and enter their prices and expected delivery dates
/// </summary>
/// <remarks>
/// The component only raises events; the page changes the draft and sends the commands.
/// </remarks>
public partial class AddOrderItemsForm
{
    #region Properties

    /// <summary>
    /// Chosen volumes
    /// </summary>
    [Parameter]
    [EditorRequired]
    public required OrderItemsDraft Draft { get; set; }

    /// <summary>
    /// Identifiers of the volumes that are not offered, because they are already open in the order
    /// </summary>
    [Parameter]
    [EditorRequired]
    public required IReadOnlySet<Guid> ExcludedVolumeIds { get; set; }

    /// <summary>
    /// Whether missing volumes and invalid values are reported
    /// </summary>
    [Parameter]
    public bool ShowErrors { get; set; }

    /// <summary>
    /// Whether commands are locked for a moment, so that a double tap does not trigger a button that has just appeared
    /// </summary>
    [Parameter]
    public bool IsLocked { get; set; }

    /// <summary>
    /// Raised with the identifier of a volume when the user selects or deselects it in the search
    /// </summary>
    [Parameter]
    public EventCallback<Guid> OnVolumeToggled { get; set; }

    /// <summary>
    /// Raised with the identifier of a chosen volume when the user removes it
    /// </summary>
    [Parameter]
    public EventCallback<Guid> OnItemRemoved { get; set; }

    /// <summary>
    /// Raised after a value of a chosen volume was changed
    /// </summary>
    [Parameter]
    public EventCallback OnChanged { get; set; }

    /// <summary>
    /// Raised when the user adds the chosen volumes to the order
    /// </summary>
    [Parameter]
    public EventCallback OnSubmitted { get; set; }

    /// <summary>
    /// Raised when the user closes the form without adding the volumes
    /// </summary>
    [Parameter]
    public EventCallback OnCancelled { get; set; }

    #endregion // Properties
}