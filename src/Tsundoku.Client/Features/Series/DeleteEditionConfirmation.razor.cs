using Microsoft.AspNetCore.Components;

using Tsundoku.Shared.Features.Series;

namespace Tsundoku.Client.Features.Series;

/// <summary>
/// Asks for confirmation before an edition is deleted with its volumes
/// </summary>
public partial class DeleteEditionConfirmation
{
    #region Properties

    /// <summary>
    /// Edition to delete
    /// </summary>
    [Parameter]
    [EditorRequired]
    public required EditionDto Edition { get; set; }

    /// <summary>
    /// Number of volumes deleted with the edition
    /// </summary>
    [Parameter]
    public int VolumeCount { get; set; }

    /// <summary>
    /// Number of order items deleted with the edition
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
    /// Raised when the user keeps the edition
    /// </summary>
    [Parameter]
    public EventCallback OnCancelled { get; set; }

    #endregion // Properties
}