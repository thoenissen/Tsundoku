using Microsoft.AspNetCore.Components;

using Tsundoku.Client.Features.Sync;
using Tsundoku.Client.Infrastructure.Controls;
using Tsundoku.Shared.Features.Series;
using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Client.Features.Scan;

/// <summary>
/// Page that scans books, either to mark their volumes as received or to check whether they are part of the collection
/// </summary>
public partial class ScanPage : IAsyncDisposable
{
    #region Fields

    /// <summary>
    /// Locks the buttons of the receipts for a moment after they may have moved
    /// </summary>
    private readonly ControlLock _controlLock = new();

    /// <summary>
    /// Whether the start of the feedback has finished, successfully or not. The tap that starts the camera also allows the sound, so the
    /// scanner is not shown before.
    /// </summary>
    private bool _hasFeedbackStarted;

    /// <summary>
    /// Whether a switch of the mode has removed a result since the last scan. The scanner does not report a book again that is still in
    /// front of the camera, so the page has to explain it.
    /// </summary>
    private bool _isSwitchHintShown;

    #endregion // Fields

    #region Properties

    /// <summary>
    /// Collection containing the volumes
    /// </summary>
    [Inject]
    public required CollectionStore Store { get; set; }

    /// <summary>
    /// Mode, results and receipts
    /// </summary>
    [Inject]
    public required ScanSession Session { get; set; }

    /// <summary>
    /// Sound and vibration
    /// </summary>
    [Inject]
    public required ScanFeedback Feedback { get; set; }

    /// <summary>
    /// Measures the lock
    /// </summary>
    [Inject]
    public required TimeProvider TimeProvider { get; set; }

    /// <summary>
    /// Loads the application again
    /// </summary>
    [Inject]
    public required NavigationManager Navigation { get; set; }

    /// <summary>
    /// Whether the buttons of the receipts are locked, because a scan or an answer may have moved them under the finger
    /// </summary>
    private bool IsLocked => _controlLock.IsLocked(GetControls());

    /// <summary>
    /// Volume with the ISBN checked last, or <see langword="null"/> if there is none
    /// </summary>
    private VolumeDto? CheckedVolume => Session.CheckedIsbn is { } isbn
                                            ? Store.FindVolumeByIsbn(isbn)
                                            : null;

    /// <summary>
    /// Edition of <see cref="CheckedVolume"/>
    /// </summary>
    private EditionDto? CheckedEdition => CheckedVolume is { } volume
                                              ? Store.FindEdition(volume.EditionId)
                                              : null;

    /// <summary>
    /// Whether a change of a receipt was not saved or not confirmed
    /// </summary>
    private bool HasReceiptProblem => Session.Receipts.Any(receipt => receipt.Problem != ScanReceiptProblem.None);

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Gets the state that decides which buttons are shown and where
    /// </summary>
    /// <returns>The state, which can be compared with another one</returns>
    private object GetControls()
    {
        return (Store.IsLoaded, Store.HasLoadFailed, Session.Revision);
    }

    /// <summary>
    /// Handles a scanned ISBN without waiting for the server or the feedback, so that the next book can be scanned at once
    /// </summary>
    /// <param name="isbn">ISBN</param>
    private void HandleScan(string isbn)
    {
        _isSwitchHintShown = false;

        if (Session.Mode == ScanMode.Check)
        {
            Session.Check(isbn);
        }
        else
        {
            _ = Feedback.SignalAsync(Session.Receive(isbn));
        }
    }

    /// <summary>
    /// Switches the mode
    /// </summary>
    /// <param name="mode">New mode</param>
    private void SwitchMode(ScanMode mode)
    {
        if (Session.SwitchMode(mode))
        {
            _isSwitchHintShown = true;
        }
    }

    /// <summary>
    /// Undoes a receipt unless the buttons are locked
    /// </summary>
    /// <param name="receipt">Receipt</param>
    private void Undo(ScanReceipt receipt)
    {
        // A second tap can arrive before the buttons are rendered as disabled.
        if (IsLocked == false)
        {
            Session.Undo(receipt);
        }
    }

    /// <summary>
    /// Sends an unanswered change again unless the buttons are locked
    /// </summary>
    /// <param name="receipt">Receipt</param>
    private void Retry(ScanReceipt receipt)
    {
        if (IsLocked == false)
        {
            Session.Retry(receipt);
        }
    }

    /// <summary>
    /// Loads the application again, which repeats the failed load of the collection
    /// </summary>
    private void Reload()
    {
        Navigation.Refresh(true);
    }

    /// <summary>
    /// Renders the page after the collection or the session has changed
    /// </summary>
    private void OnChanged()
    {
        InvokeAsync(StateHasChanged);
    }

    /// <summary>
    /// Signals that an earlier receipt was not saved. The mode <see cref="ScanMode.Check"/> is silent and only shows a text.
    /// </summary>
    private void OnReceiptFailed()
    {
        if (Session.Mode == ScanMode.Receive)
        {
            _ = Feedback.SignalAsync(ReceiveOutcome.Failed);
        }
    }

    #endregion // Methods

    #region ComponentBase

    /// <inheritdoc/>
    protected override async Task OnInitializedAsync()
    {
        Store.Changed += OnChanged;
        Session.Changed += OnChanged;
        Session.ReceiptFailed += OnReceiptFailed;

        await Feedback.StartAsync();

        _hasFeedbackStarted = true;
    }

    /// <inheritdoc/>
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (await _controlLock.StartAsync(GetControls(), TimeProvider))
        {
            StateHasChanged();
        }
    }

    #endregion // ComponentBase

    #region IAsyncDisposable

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        Store.Changed -= OnChanged;
        Session.Changed -= OnChanged;
        Session.ReceiptFailed -= OnReceiptFailed;

        _controlLock.Dispose();

        await Feedback.StopAsync();

        GC.SuppressFinalize(this);
    }

    #endregion // IAsyncDisposable
}