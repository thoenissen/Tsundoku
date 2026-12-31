using Microsoft.AspNetCore.Components;

using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Client.Features.Volumes;

/// <summary>
/// Actions for the selected volumes
/// </summary>
public partial class VolumeSelectionBar
{
    #region Properties

    /// <summary>
    /// Number of selected volumes
    /// </summary>
    [Parameter]
    public int Count { get; set; }

    /// <summary>
    /// Whether commands are locked for a moment, so that a double tap does not trigger a button that has just appeared
    /// </summary>
    [Parameter]
    public bool IsLocked { get; set; }

    /// <summary>
    /// Whether at least one of the selected volumes can be ordered
    /// </summary>
    [Parameter]
    public bool CanOrder { get; set; }

    /// <summary>
    /// Raised when the user chooses the new status of the selected volumes
    /// </summary>
    [Parameter]
    public EventCallback<VolumeStatus> OnStatusSelected { get; set; }

    /// <summary>
    /// Raised when the user orders the selected volumes
    /// </summary>
    [Parameter]
    public EventCallback OnOrdered { get; set; }

    /// <summary>
    /// Raised when the user ends the selection without a change
    /// </summary>
    [Parameter]
    public EventCallback OnCancelled { get; set; }

    #endregion // Properties
}