using Microsoft.AspNetCore.Components;

using Tsundoku.Client.Infrastructure.Localization;
using Tsundoku.Shared.Features.Series;
using Tsundoku.Shared.Features.Sync;

namespace Tsundoku.Client.Features.Series;

/// <summary>
/// Form that adds an edition with its volumes to a series or changes the values of an edition
/// </summary>
public partial class EditionForm
{
    #region Fields

    /// <summary>
    /// Edition in the version with which the form was opened, or <see langword="null"/> to add an edition
    /// </summary>
    /// <remarks>
    /// An update replaces all values. It is therefore based on the version whose values the user has seen, so that the server recognizes
    /// a conflict with a change another user has made in the meantime.
    /// </remarks>
    private EditionDto? _edition;

    /// <summary>
    /// Entered values
    /// </summary>
    private EditionInput _input = new();

    /// <summary>
    /// Whether the errors of the entered values are shown
    /// </summary>
    private bool _isValidated;

    #endregion // Fields

    #region Properties

    /// <summary>
    /// Identifier of the series the edition belongs to
    /// </summary>
    [Parameter]
    [EditorRequired]
    public Guid SeriesId { get; set; }

    /// <summary>
    /// Edition to change, or <see langword="null"/> to add one; later changes of the parameter have no effect
    /// </summary>
    [Parameter]
    public EditionDto? Edition { get; set; }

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

    /// <summary>
    /// Provides the language preselected for a new edition
    /// </summary>
    [Inject]
    public required CultureService CultureService { get; set; }

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Checks the entered values and submits the commands that save them
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task SubmitAsync()
    {
        _isValidated = true;

        if (_input.IsValid)
        {
            await OnSubmitted.InvokeAsync(_edition == null
                                              ? EditionCommands.Create(SeriesId, _input)
                                              : [EditionCommands.Update(_edition, _input)]);
        }
    }

    #endregion // Methods

    #region ComponentBase

    /// <inheritdoc/>
    protected override void OnInitialized()
    {
        _edition = Edition;
        _input = Edition == null
                     ? EditionInput.FromCulture(CultureService.CurrentCulture)
                     : EditionInput.FromEdition(Edition);
    }

    #endregion // ComponentBase
}