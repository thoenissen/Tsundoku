using Microsoft.AspNetCore.Components;

using Tsundoku.Client.Features.Sync;
using Tsundoku.Client.Features.Volumes;

namespace Tsundoku.Client.Features.Scan;

/// <summary>
/// Volumes received by scanning, each of which can be undone
/// </summary>
/// <remarks>
/// The component only raises events; the page regards the lock and changes the session.
/// </remarks>
public partial class ScanReceiptList
{
    #region Properties

    /// <summary>
    /// Receipts to show
    /// </summary>
    [Parameter]
    [EditorRequired]
    public required IReadOnlyList<ScanReceipt> Receipts { get; set; }

    /// <summary>
    /// Whether the buttons are locked for a moment, because a new entry has moved them
    /// </summary>
    [Parameter]
    public bool IsLocked { get; set; }

    /// <summary>
    /// Raised when the user undoes a receipt
    /// </summary>
    [Parameter]
    public EventCallback<ScanReceipt> OnUndone { get; set; }

    /// <summary>
    /// Raised when the user sends an unanswered change again
    /// </summary>
    [Parameter]
    public EventCallback<ScanReceipt> OnRetried { get; set; }

    /// <summary>
    /// Decides whether a receipt can be undone or its last change sent again
    /// </summary>
    [Inject]
    public required ScanSession Session { get; set; }

    /// <summary>
    /// Collection containing the series of the volumes
    /// </summary>
    [Inject]
    public required CollectionStore Store { get; set; }

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Gets the accessible name of a button, which tells the buttons of the entries apart
    /// </summary>
    /// <param name="text">Text of the button</param>
    /// <param name="receipt">Receipt of the entry</param>
    /// <returns>The text followed by the title of the volume</returns>
    private string GetLabel(string text, ScanReceipt receipt)
    {
        var series = Store.FindEdition(receipt.Volume.EditionId) is { } edition
                         ? Store.FindSeries(edition.SeriesId)
                         : null;

        return $"{text}: {VolumeText.GetTitle(receipt.Volume, series, L)}";
    }

    #endregion // Methods
}