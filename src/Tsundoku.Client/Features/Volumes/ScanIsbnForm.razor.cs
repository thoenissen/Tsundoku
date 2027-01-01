using Microsoft.AspNetCore.Components;

using Tsundoku.Client.Features.Sync;
using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Client.Features.Volumes;

/// <summary>
/// Scans the ISBN of a volume and asks for confirmation before it is assigned
/// </summary>
public partial class ScanIsbnForm
{
    #region Fields

    /// <summary>
    /// Shown ISBN, or <see langword="null"/> if none was scanned
    /// </summary>
    private string? _isbn;

    /// <summary>
    /// ISBN the volume has without the change that is being saved, or <see langword="null"/> if it has none
    /// </summary>
    private string? _currentIsbn;

    /// <summary>
    /// Volume that has the shown ISBN without the change that is being saved, or <see langword="null"/> if there is none
    /// </summary>
    private VolumeDto? _owner;

    #endregion // Fields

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
    /// Whether a change is being saved, during which the form stays as it is: the collection already shows the change, so the form would
    /// refuse the ISBN that has just been confirmed
    /// </summary>
    [Parameter]
    public bool IsSaving { get; set; }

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
    /// Whether the ISBN can be assigned, which is not possible if this or another volume already has it
    /// </summary>
    private bool CanConfirm => _isbn != null && _owner == null;

    #endregion // Properties

    #region ComponentBase

    /// <inheritdoc/>
    protected override void OnParametersSet()
    {
        if (IsSaving)
        {
            return;
        }

        _isbn = ScannedIsbn;
        _currentIsbn = Volume.Isbn;
        _owner = ScannedIsbn == null
                     ? null
                     : Store.FindVolumeByIsbn(ScannedIsbn);
    }

    #endregion // ComponentBase
}