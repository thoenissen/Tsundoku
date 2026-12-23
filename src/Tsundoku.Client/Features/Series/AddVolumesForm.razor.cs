using System.Globalization;

using Microsoft.AspNetCore.Components;

using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Client.Features.Series;

/// <summary>
/// Form that adds a range of volumes to an edition
/// </summary>
public partial class AddVolumesForm
{
    #region Fields

    /// <summary>
    /// Entered range
    /// </summary>
    private readonly AddVolumesInput _input = new();

    /// <summary>
    /// Text describing why the entered range was not added, or <see langword="null"/> if there is nothing to describe
    /// </summary>
    /// <remarks>
    /// It is determined once per attempt, because the volumes exist as soon as they are being added.
    /// </remarks>
    private string? _error;

    #endregion // Fields

    #region Properties

    /// <summary>
    /// Volumes of the edition
    /// </summary>
    [Parameter]
    [EditorRequired]
    public required IReadOnlyList<VolumeDto> Volumes { get; set; }

    /// <summary>
    /// Whether commands are locked for a moment, so that a double tap does not trigger a button that has just appeared
    /// </summary>
    [Parameter]
    public bool IsLocked { get; set; }

    /// <summary>
    /// Raised with the numbers of the volumes to add
    /// </summary>
    [Parameter]
    public EventCallback<IReadOnlyList<decimal>> OnSubmitted { get; set; }

    /// <summary>
    /// Raised when the user closes the form without a change
    /// </summary>
    [Parameter]
    public EventCallback OnCancelled { get; set; }

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Checks the range and submits the numbers the edition does not have yet
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task SubmitAsync()
    {
        _error = null;

        if (_input.ParseNumbers() is not { } numbers)
        {
            _error = L["SeriesDetail.VolumeRangeInvalid", EditionInput.MaxVolumeCount];

            return;
        }

        var missingNumbers = numbers.Except(Volumes.Select(volume => volume.Number))
                                    .ToList();

        if (missingNumbers.Count == 0)
        {
            _error = L["SeriesDetail.VolumesExist"];

            return;
        }

        await OnSubmitted.InvokeAsync(missingNumbers);
    }

    #endregion // Methods

    #region ComponentBase

    /// <inheritdoc/>
    protected override void OnInitialized()
    {
        _input.From = EditionCommands.GetNextNumber(Volumes).ToString(CultureInfo.InvariantCulture);
    }

    #endregion // ComponentBase
}