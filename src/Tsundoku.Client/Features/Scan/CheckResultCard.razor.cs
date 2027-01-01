using Microsoft.AspNetCore.Components;

using Tsundoku.Client.Features.Sync;
using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Client.Features.Scan;

/// <summary>
/// Shows whether the volume scanned last in the mode <see cref="ScanMode.Check"/> is owned, ordered or missing
/// </summary>
public partial class CheckResultCard
{
    #region Properties

    /// <summary>
    /// Scanned ISBN
    /// </summary>
    [Parameter]
    [EditorRequired]
    public required string Isbn { get; set; }

    /// <summary>
    /// Current volume with the ISBN, or <see langword="null"/> if there is none
    /// </summary>
    [Parameter]
    [EditorRequired]
    public required VolumeDto? Volume { get; set; }

    /// <summary>
    /// Decides whether the volume is pre-ordered
    /// </summary>
    [Inject]
    public required CollectionCalendar Calendar { get; set; }

    /// <summary>
    /// Whether the volume is pre-ordered, which is shown instead of its status
    /// </summary>
    private bool IsPreOrdered => Volume is { } volume && Calendar.IsPreOrdered(volume);

    /// <summary>
    /// Text that answers whether the volume still has to be bought
    /// </summary>
    private string StatusText => Volume?.Status switch
                                 {
                                     VolumeStatus.Received => L["Scan.Owned"],
                                     VolumeStatus.Ordered when IsPreOrdered => L["VolumeStatus.PreOrdered"],
                                     VolumeStatus.Ordered => L["VolumeStatus.Ordered"],
                                     _ => L["Scan.Missing"]
                                 };

    #endregion // Properties
}