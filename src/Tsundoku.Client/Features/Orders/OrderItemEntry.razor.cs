using System.Globalization;

using Microsoft.AspNetCore.Components;

using Tsundoku.Client.Components;
using Tsundoku.Client.Features.Sync;
using Tsundoku.Client.Features.Volumes;
using Tsundoku.Shared.Features.Orders;
using Tsundoku.Shared.Features.Series;
using Tsundoku.Shared.Features.Sync;
using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Client.Features.Orders;

/// <summary>
/// Item on the page of an order with its volume and its actions
/// </summary>
/// <remarks>
/// The component only raises events; the page sends the commands.
/// </remarks>
public partial class OrderItemEntry
{
    #region Properties

    /// <summary>
    /// Item to show
    /// </summary>
    [Parameter]
    [EditorRequired]
    public required OrderItemDto Item { get; set; }

    /// <summary>
    /// Open form of the item, or <see cref="OrderDetailEditor.None"/> if the open form does not belong to it
    /// </summary>
    [Parameter]
    public OrderDetailEditor Editor { get; set; }

    /// <summary>
    /// Whether the actions of the item are offered
    /// </summary>
    [Parameter]
    public bool HasActions { get; set; }

    /// <summary>
    /// Whether commands are locked for a moment, so that a double tap does not trigger a button that has just appeared
    /// </summary>
    [Parameter]
    public bool IsLocked { get; set; }

    /// <summary>
    /// Raised when the user opens a form of the item
    /// </summary>
    [Parameter]
    public EventCallback<OrderDetailEditor> OnEditorOpened { get; set; }

    /// <summary>
    /// Raised when the user closes the form without a change
    /// </summary>
    [Parameter]
    public EventCallback OnEditorClosed { get; set; }

    /// <summary>
    /// Raised with the commands that change the item
    /// </summary>
    [Parameter]
    public EventCallback<IReadOnlyList<SyncCommand>> OnSubmitted { get; set; }

    /// <summary>
    /// Collection containing the ordered volume
    /// </summary>
    [Inject]
    public required CollectionStore Store { get; set; }

    /// <summary>
    /// Ordered volume, or <see langword="null"/> if it does not exist
    /// </summary>
    private VolumeDto? Volume => Store.FindVolume(Item.VolumeId);

    /// <summary>
    /// Edition of the volume
    /// </summary>
    private EditionDto? Edition => Volume is { } volume
                                       ? Store.FindEdition(volume.EditionId)
                                       : null;

    /// <summary>
    /// Series of the volume
    /// </summary>
    private SeriesDto? Series => Edition is { } edition
                                     ? Store.FindSeries(edition.SeriesId)
                                     : null;

    /// <summary>
    /// Title of the series and the volume, or a placeholder if the volume does not exist
    /// </summary>
    private string Title
    {
        get
        {
            if (Volume is not { } volume)
            {
                return ValueText.MissingValue;
            }

            var volumeTitle = string.IsNullOrWhiteSpace(volume.Label)
                                  ? L["VolumeDetail.Title", VolumeText.FormatNumber(volume.Number, CultureInfo.CurrentCulture)].Value
                                  : volume.Label;

            return Series is { } series
                       ? $"{series.TitleRomaji} – {volumeTitle}"
                       : volumeTitle;
        }
    }

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Submits the command that cancels the item
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private Task CancelAsync()
    {
        return OnSubmitted.InvokeAsync([OrderCommands.CancelItem(Item)]);
    }

    #endregion // Methods
}