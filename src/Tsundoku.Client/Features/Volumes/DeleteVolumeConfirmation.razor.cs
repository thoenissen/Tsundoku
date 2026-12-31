using Microsoft.AspNetCore.Components;

namespace Tsundoku.Client.Features.Volumes;

/// <summary>
/// Asks for confirmation before a volume is deleted
/// </summary>
public partial class DeleteVolumeConfirmation
{
    #region Properties

    /// <summary>
    /// Title of the volume to delete
    /// </summary>
    [Parameter]
    [EditorRequired]
    public required string Title { get; set; }

    /// <summary>
    /// Number of order items deleted with the volume
    /// </summary>
    [Parameter]
    public int OrderItemCount { get; set; }

    /// <summary>
    /// Whether commands are locked for a moment, so that a double tap does not trigger a button that has just appeared
    /// </summary>
    [Parameter]
    public bool IsLocked { get; set; }

    /// <summary>
    /// Raised when the user confirms the deletion
    /// </summary>
    [Parameter]
    public EventCallback OnConfirmed { get; set; }

    /// <summary>
    /// Raised when the user keeps the volume
    /// </summary>
    [Parameter]
    public EventCallback OnCancelled { get; set; }

    #endregion // Properties
}