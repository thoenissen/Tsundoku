using Microsoft.AspNetCore.Components;

using Tsundoku.Shared.Features.Series;

namespace Tsundoku.Client.Features.Series;

/// <summary>
/// Asks for confirmation before a series is deleted with its editions and volumes
/// </summary>
public partial class DeleteSeriesConfirmation
{
    #region Properties

    /// <summary>
    /// Series to delete
    /// </summary>
    [Parameter]
    [EditorRequired]
    public required SeriesDto Series { get; set; }

    /// <summary>
    /// Number of editions deleted with the series
    /// </summary>
    [Parameter]
    public int EditionCount { get; set; }

    /// <summary>
    /// Number of volumes deleted with the series
    /// </summary>
    [Parameter]
    public int VolumeCount { get; set; }

    /// <summary>
    /// Number of order items deleted with the series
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
    /// Raised when the user keeps the series
    /// </summary>
    [Parameter]
    public EventCallback OnCancelled { get; set; }

    #endregion // Properties
}