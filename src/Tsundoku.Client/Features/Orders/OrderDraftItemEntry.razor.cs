using Microsoft.AspNetCore.Components;

using Tsundoku.Client.Features.Sync;
using Tsundoku.Client.Features.Volumes;
using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Client.Features.Orders;

/// <summary>
/// Volume chosen for a new or an existing order, with the values entered for it
/// </summary>
/// <remarks>
/// The component only raises events; the page changes the draft.
/// </remarks>
public partial class OrderDraftItemEntry
{
    #region Properties

    /// <summary>
    /// Item to show
    /// </summary>
    [Parameter]
    [EditorRequired]
    public required OrderDraftItem Item { get; set; }

    /// <summary>
    /// Whether invalid values are reported
    /// </summary>
    [Parameter]
    public bool ShowErrors { get; set; }

    /// <summary>
    /// Whether the item cannot be removed for a moment, so that a double tap does not remove the next one, which moves up
    /// </summary>
    [Parameter]
    public bool IsLocked { get; set; }

    /// <summary>
    /// Raised after a value was changed
    /// </summary>
    [Parameter]
    public EventCallback OnChanged { get; set; }

    /// <summary>
    /// Raised when the user removes the item
    /// </summary>
    [Parameter]
    public EventCallback OnRemoved { get; set; }

    /// <summary>
    /// Collection containing the current volume
    /// </summary>
    [Inject]
    public required CollectionStore Store { get; set; }

    /// <summary>
    /// Decides whether the volume is pre-ordered
    /// </summary>
    [Inject]
    public required CollectionCalendar Calendar { get; set; }

    /// <summary>
    /// Current volume, or <see langword="null"/> if it was deleted in the meantime
    /// </summary>
    private VolumeDto? Volume => Store.FindVolume(Item.Volume.Id);

    /// <summary>
    /// Whether the volume is already pre-ordered
    /// </summary>
    private bool IsPreOrdered => Volume is { } volume && Calendar.IsPreOrdered(volume);

    /// <summary>
    /// Title of the series and the volume
    /// </summary>
    private string Title => VolumeText.GetTitle(Item.Volume, Item.Series, L);

    #endregion // Properties
}