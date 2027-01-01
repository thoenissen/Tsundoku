using Microsoft.AspNetCore.Components;

namespace Tsundoku.Client.Features.Scan;

/// <summary>
/// Scanned ISBNs that still have to be assigned or dismissed
/// </summary>
/// <remarks>
/// The component only raises events; the page regards the lock and changes the scans.
/// </remarks>
public partial class UnresolvedScanList
{
    #region Properties

    /// <summary>
    /// Entries to show
    /// </summary>
    [Parameter]
    [EditorRequired]
    public required IReadOnlyList<UnresolvedScanOverviewEntry> Entries { get; set; }

    /// <summary>
    /// Whether the buttons are locked for a moment, because a change has moved them
    /// </summary>
    [Parameter]
    public bool IsLocked { get; set; }

    /// <summary>
    /// Raised with the ISBN when the user wants to assign it
    /// </summary>
    [Parameter]
    public EventCallback<string> OnAssigned { get; set; }

    /// <summary>
    /// Raised with the ISBN when the user dismisses the scan
    /// </summary>
    [Parameter]
    public EventCallback<string> OnDismissed { get; set; }

    /// <summary>
    /// Raised with the ISBN when the user sends the scan or its assignment again
    /// </summary>
    [Parameter]
    public EventCallback<string> OnRetried { get; set; }

    /// <summary>
    /// Provides the time zone of the device
    /// </summary>
    [Inject]
    public required TimeProvider TimeProvider { get; set; }

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Gets the accessible name of a button, which tells the buttons of the entries apart
    /// </summary>
    /// <param name="text">Text of the button</param>
    /// <param name="entry">Entry</param>
    /// <returns>The text followed by the ISBN</returns>
    private string GetLabel(string text, UnresolvedScanOverviewEntry entry)
    {
        return $"{text}: {L["Scan.Isbn", entry.Isbn]}";
    }

    #endregion // Methods
}