using Microsoft.AspNetCore.Components;

using Tsundoku.Client.Features.Sync;
using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Client.Features.Volumes;

/// <summary>
/// Scans the ISBN of a volume and asks for confirmation before it is assigned
/// </summary>
public partial class ScanIsbnForm
{
    #region Properties

    /// <summary>
    /// Volume that gets the ISBN
    /// </summary>
    [Parameter]
    [EditorRequired]
    public required VolumeDto Volume { get; set; }

    /// <summary>
    /// ISBN scanned last, or <see langword="null"/> if there is none
    /// </summary>
    [Parameter]
    [EditorRequired]
    public required string? ScannedIsbn { get; set; }

    /// <summary>
    /// Whether commands are locked for a moment, so that a tap does not trigger a button that has just appeared
    /// </summary>
    [Parameter]
    public bool IsLocked { get; set; }

    /// <summary>
    /// Raised with the ISBN after a scan
    /// </summary>
    [Parameter]
    public EventCallback<string> OnScanned { get; set; }

    /// <summary>
    /// Raised with the ISBN when the user confirms it
    /// </summary>
    [Parameter]
    public EventCallback<string> OnConfirmed { get; set; }

    /// <summary>
    /// Raised when the user closes the form
    /// </summary>
    [Parameter]
    public EventCallback OnCancelled { get; set; }

    /// <summary>
    /// Collection containing the volumes
    /// </summary>
    [Inject]
    public required CollectionStore Store { get; set; }

    /// <summary>
    /// Volume that already has the scanned ISBN, or <see langword="null"/> if there is none
    /// </summary>
    private VolumeDto? Owner => ScannedIsbn == null
                                    ? null
                                    : Store.FindVolumeByIsbn(ScannedIsbn);

    /// <summary>
    /// Whether the ISBN can be assigned, which is not possible if this or another volume already has it
    /// </summary>
    private bool CanConfirm => ScannedIsbn != null && Owner == null;

    #endregion // Properties
}