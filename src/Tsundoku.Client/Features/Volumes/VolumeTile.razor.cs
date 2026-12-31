using System.Globalization;

using Microsoft.AspNetCore.Components;

using Tsundoku.Client.Features.Progress;
using Tsundoku.Client.Features.Sync;
using Tsundoku.Shared.Features.Progress;
using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Client.Features.Volumes;

/// <summary>
/// Tile showing the number, the status and the readers of a volume, which opens the volume or selects it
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
    /// Read states of all users, or none if the tile does not show the readers
    /// </summary>
    [Parameter]
    public IReadOnlyList<VolumeReadState> ReadStates { get; set; } = [];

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
    /// Texts naming the users who have read the volume and the ones who are currently reading it; empty if there are none
    /// </summary>
    private IReadOnlyList<string> ReaderTexts
    {
        get
        {
            var texts = new List<string>();
            var readers = GetNames(ReadState.Read);
            var currentReaders = GetNames(ReadState.CurrentlyReading);

            if (readers.Length > 0)
            {
                texts.Add(L["ReadState.ReadBy", readers]);
            }

            if (currentReaders.Length > 0)
            {
                texts.Add(L["ReadState.CurrentlyReadBy", currentReaders]);
            }

            return texts;
        }
    }

    /// <summary>
    /// Text for everyone who sees neither the color and the icon of the status nor the avatars
    /// </summary>
    private string HiddenText => string.Join(". ", ReaderTexts.Prepend(StatusText));

    /// <summary>
    /// Tooltip, which also shows a label that does not fit into the tile and names the readers
    /// </summary>
    private string Title => string.Join(" – ", ReaderTexts.Prepend(StatusText).Prepend(Text));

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

    #region Methods

    /// <summary>
    /// Gets the names of the users with a read state
    /// </summary>
    /// <param name="state">Read state</param>
    /// <returns>The names separated by commas</returns>
    private string GetNames(ReadState state)
    {
        return string.Join(", ", ReadStates.Where(entry => entry.State == state).Select(entry => entry.User.DisplayName));
    }

    #endregion // Methods
}