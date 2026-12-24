using System.Globalization;

using Microsoft.AspNetCore.Components;

using Tsundoku.Client.Features.Sync;
using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Client.Features.Volumes;

/// <summary>
/// Tile showing the number and the status of a volume, which opens the volume or selects it
/// </summary>
public partial class VolumeTile
{
    #region Properties

    /// <summary>
    /// Volume to show
    /// </summary>
    [Parameter]
    [EditorRequired]
    public required VolumeDto Volume { get; set; }

    /// <summary>
    /// Whether a tap selects the volume instead of opening it
    /// </summary>
    [Parameter]
    public bool IsSelecting { get; set; }

    /// <summary>
    /// Whether the volume is selected
    /// </summary>
    [Parameter]
    public bool IsSelected { get; set; }

    /// <summary>
    /// Raised when the user selects or deselects the volume
    /// </summary>
    [Parameter]
    public EventCallback OnToggled { get; set; }

    /// <summary>
    /// Decides whether the volume is pre-ordered
    /// </summary>
    [Inject]
    public required CollectionCalendar Calendar { get; set; }

    /// <summary>
    /// Whether the volume is pre-ordered
    /// </summary>
    private bool IsPreOrdered => Calendar.IsPreOrdered(Volume);

    /// <summary>
    /// Label of the volume, or its number without trailing zeros
    /// </summary>
    private string Text => VolumeText.GetLabelOrNumber(Volume, CultureInfo.CurrentCulture);

    /// <summary>
    /// Localized status, or the text of a pre-ordered volume
    /// </summary>
    private string StatusText => IsPreOrdered
                                     ? L["VolumeStatus.PreOrdered"]
                                     : L[$"VolumeStatus.{Volume.Status}"];

    /// <summary>
    /// Tooltip, which also shows a label that does not fit into the tile
    /// </summary>
    private string Title => $"{Text} – {StatusText}";

    /// <summary>
    /// CSS classes, of which the last one carries the color of the status, also if the volume is pre-ordered
    /// </summary>
    private string CssClass => Volume.Status switch
                               {
                                   VolumeStatus.Wishlist => "volume-tile volume-tile--wishlist",
                                   VolumeStatus.Ordered => "volume-tile volume-tile--ordered",
                                   VolumeStatus.Received => "volume-tile volume-tile--received",
                                   _ => "volume-tile volume-tile--not-owned"
                               };

    #endregion // Properties
}