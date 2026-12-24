using Microsoft.AspNetCore.Components;

using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Client.Features.Volumes;

/// <summary>
/// One button per status of a volume
/// </summary>
public partial class VolumeStatusButtons
{
    #region Properties

    /// <summary>
    /// Current status, or <see langword="null"/> if the buttons do not show one
    /// </summary>
    [Parameter]
    public VolumeStatus? Selected { get; set; }

    /// <summary>
    /// Whether the buttons are disabled
    /// </summary>
    [Parameter]
    public bool IsDisabled { get; set; }

    /// <summary>
    /// Raised when the user chooses a status, which can be the current one
    /// </summary>
    [Parameter]
    public EventCallback<VolumeStatus> OnStatusSelected { get; set; }

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Gets whether the button of a status is pressed
    /// </summary>
    /// <param name="status">Status</param>
    /// <returns>The value of the attribute, or <see langword="null"/> to omit it if the buttons do not show the current status</returns>
    private string? GetPressed(VolumeStatus status)
    {
        if (Selected == null)
        {
            return null;
        }

        return Selected == status
                   ? "true"
                   : "false";
    }

    #endregion // Methods
}