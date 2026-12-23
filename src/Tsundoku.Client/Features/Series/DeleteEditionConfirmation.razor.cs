using Microsoft.AspNetCore.Components;

using Tsundoku.Shared.Features.Series;

namespace Tsundoku.Client.Features.Series;

/// <summary>
/// Asks for confirmation before an edition is deleted with its volumes
/// </summary>
/// <remarks>
/// The confirmation replaces the actions of the edition, so its button can appear under the finger that opened it. It is therefore
/// disabled for a moment, so that a double tap does not delete the edition.
/// </remarks>
public partial class DeleteEditionConfirmation : IDisposable
{
    #region Fields

    /// <summary>
    /// Time after which the deletion can be confirmed, which is longer than the pause between the taps of a double tap
    /// </summary>
    private static readonly TimeSpan _confirmationDelay = TimeSpan.FromSeconds(1);

    /// <summary>
    /// Ends the delay when the confirmation is closed
    /// </summary>
    private readonly CancellationTokenSource _closed = new();

    /// <summary>
    /// Whether the deletion can be confirmed
    /// </summary>
    private bool _canConfirm;

    #endregion // Fields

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
    /// Raised when the user confirms the deletion
    /// </summary>
    [Parameter]
    public EventCallback OnConfirmed { get; set; }

    /// <summary>
    /// Raised when the user keeps the edition
    /// </summary>
    [Parameter]
    public EventCallback OnCancelled { get; set; }

    /// <summary>
    /// Measures the delay
    /// </summary>
    [Inject]
    public required TimeProvider TimeProvider { get; set; }

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Confirms the deletion unless the confirmation has just been opened
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task ConfirmAsync()
    {
        // A second tap can arrive before the button is rendered as disabled.
        if (_canConfirm)
        {
            await OnConfirmed.InvokeAsync();
        }
    }

    #endregion // Methods

    #region ComponentBase

    /// <inheritdoc/>
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (firstRender == false)
        {
            return;
        }

        // The delay starts after the first rendering, because rendering many volumes can take longer than a double tap.
        try
        {
            await Task.Delay(_confirmationDelay, TimeProvider, _closed.Token);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        _canConfirm = true;

        StateHasChanged();
    }

    #endregion // ComponentBase

    #region IDisposable

    /// <inheritdoc/>
    public void Dispose()
    {
        _closed.Cancel();
        _closed.Dispose();

        GC.SuppressFinalize(this);
    }

    #endregion // IDisposable
}