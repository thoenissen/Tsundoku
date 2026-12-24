using System.Globalization;

using Microsoft.AspNetCore.Components;

using Tsundoku.Shared.Features.Sync;
using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Client.Features.Volumes;

/// <summary>
/// Form that changes the values of a volume except its status and its cover
/// </summary>
public partial class VolumeForm
{
    #region Fields

    /// <summary>
    /// Volume in the version with which the form was opened, or <see langword="null"/> before the initialization
    /// </summary>
    /// <remarks>
    /// An update replaces all values. It is therefore based on the version whose values the user has seen, so that the server recognizes
    /// a conflict with a change another user has made in the meantime.
    /// </remarks>
    private VolumeDto? _volume;

    /// <summary>
    /// Entered values
    /// </summary>
    private VolumeInput _input = new();

    /// <summary>
    /// Whether the errors of the entered values are shown
    /// </summary>
    private bool _isValidated;

    #endregion // Fields

    #region Properties

    /// <summary>
    /// Volume to change; later changes of the parameter have no effect
    /// </summary>
    [Parameter]
    [EditorRequired]
    public required VolumeDto Volume { get; set; }

    /// <summary>
    /// Whether commands are locked for a moment, so that a double tap does not trigger a button that has just appeared
    /// </summary>
    [Parameter]
    public bool IsLocked { get; set; }

    /// <summary>
    /// Raised with the commands that save the entered values
    /// </summary>
    [Parameter]
    public EventCallback<IReadOnlyList<SyncCommand>> OnSubmitted { get; set; }

    /// <summary>
    /// Raised when the user closes the form without a change
    /// </summary>
    [Parameter]
    public EventCallback OnCancelled { get; set; }

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Checks the entered values and submits the command that saves them
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task SubmitAsync()
    {
        _isValidated = true;

        if (_volume != null && _input.IsValid)
        {
            await OnSubmitted.InvokeAsync([VolumeCommands.Update(_volume, _input)]);
        }
    }

    #endregion // Methods

    #region ComponentBase

    /// <inheritdoc/>
    protected override void OnInitialized()
    {
        _volume = Volume;
        _input = VolumeInput.FromVolume(Volume, CultureInfo.CurrentCulture);
    }

    #endregion // ComponentBase
}