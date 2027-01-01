using Microsoft.AspNetCore.Components;

using Tsundoku.Client.Features.Sync;
using Tsundoku.Client.Infrastructure.Controls;
using Tsundoku.Shared.Features.Series;
using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Client.Features.Scan;

/// <summary>
/// Page that scans books, either to mark their volumes as received or to check whether they are part of the collection, and assigns the
/// ISBNs of scans no volume was found for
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

    /// <summary>
    /// Whether the heading of the assignment gets the focus, because the user has opened it from a list and not by a scan
    /// </summary>
    private bool _isAssignmentFocused;

    /// <summary>
    /// Number of changes of the assignment that may have moved the controls below it
    /// </summary>
    private int _assignmentRevision;

    #endregion // Fields

    #region Properties

    /// <summary>
    /// ISBN of the unresolved scan to open, or <see langword="null"/> if the page was opened without one
    /// </summary>
    [SupplyParameterFromQuery]
    public string? Isbn { get; set; }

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
    /// Local state of the unresolved scans
    /// </summary>
    [Inject]
    public required UnresolvedScanQueue Queue { get; set; }

    /// <summary>
    /// Repeats an unanswered assignment
    /// </summary>
    [Inject]
    public required VolumeAssigner Assigner { get; set; }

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
    /// Loads the application again and removes the ISBN from the address
    /// </summary>
    [Inject]
    public required NavigationManager Navigation { get; set; }

    /// <summary>
    /// ISBN the page offers to assign, or <see langword="null"/> if the last result is a volume or there is none
    /// </summary>
    private string? OpenIsbn => Session.LastResult is { Volume: null } result
                                    ? result.Isbn
                                    : null;

    /// <summary>
    /// Unresolved scans except the open one, whose state and actions are shown with the result
    /// </summary>
    private IReadOnlyList<UnresolvedScanOverviewEntry> UnresolvedScans => UnresolvedScanOverview.Create(Store, Queue)
                                                                                                .Where(entry => entry.Isbn != OpenIsbn)
                                                                                                .ToList();

    /// <summary>
    /// Whether the buttons of the receipts and the unresolved scans are locked, because a scan or an answer may have moved them under the finger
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
        // Another device can add an entry to the list of the unresolved scans, which changes neither the session nor the queue.
        var unresolvedIsbns = string.Join(',', UnresolvedScans.Select(entry => entry.Isbn));

        return (Store.IsLoaded, Store.HasLoadFailed, Session.Revision, Queue.Revision, _assignmentRevision, unresolvedIsbns);
    }

    /// <summary>
    /// Handles a scanned ISBN without waiting for the server or the feedback, so that the next book can be scanned at once
    /// </summary>
    /// <param name="isbn">ISBN</param>
    private void HandleScan(string isbn)
    {
        _isSwitchHintShown = false;
        _isAssignmentFocused = false;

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
    /// Opens the assignment of an unresolved scan unless the buttons are locked
    /// </summary>
    /// <param name="isbn">ISBN</param>
    private void Assign(string isbn)
    {
        if (IsLocked == false)
        {
            OpenScan(isbn);
        }
    }

    /// <summary>
    /// Opens the assignment of an unresolved scan
    /// </summary>
    /// <param name="isbn">ISBN</param>
    private void OpenScan(string isbn)
    {
        _isSwitchHintShown = false;
        _isAssignmentFocused = true;

        Session.Open(isbn);
    }

    /// <summary>
    /// Dismisses an unresolved scan unless the buttons are locked
    /// </summary>
    /// <param name="isbn">ISBN</param>
    private void Dismiss(string isbn)
    {
        if (IsLocked == false)
        {
            _ = Queue.DismissAsync(isbn);

            Session.Close(isbn);
        }
    }

    /// <summary>
    /// Closes the assignment unless the buttons are locked; the scan is then part of the list
    /// </summary>
    /// <param name="isbn">ISBN</param>
    private void Close(string isbn)
    {
        if (IsLocked == false)
        {
            Session.Close(isbn);
        }
    }

    /// <summary>
    /// Sends an unresolved scan or its unanswered assignment again unless the buttons are locked
    /// </summary>
    /// <param name="isbn">ISBN</param>
    private void RetryScan(string isbn)
    {
        if (IsLocked)
        {
            return;
        }

        if (Queue.Find(isbn)?.Assignment == null)
        {
            Queue.Retry(isbn);
        }
        else
        {
            _ = Assigner.RetryAsync(isbn);
        }
    }

    /// <summary>
    /// Opens the scan named in the address as soon as the collection is loaded, and then removes it from the address, so that going back
    /// does not open it again
    /// </summary>
    private void OpenRequestedScan()
    {
        if (Isbn is not { } isbn || Store.IsLoaded == false)
        {
            return;
        }

        Isbn = null;

        if (UnresolvedScanOverview.Find(Store, Queue, isbn) != null)
        {
            OpenScan(isbn);
        }

        Navigation.NavigateTo("scan", replace: true);
    }

    /// <summary>
    /// Locks the buttons after the assignment may have moved them
    /// </summary>
    private void OnAssignmentMoved()
    {
        _assignmentRevision++;
    }

    /// <summary>
    /// Loads the application again, which repeats the failed load of the collection
    /// </summary>
    private void Reload()
    {
        Navigation.Refresh(true);
    }

    /// <summary>
    /// Renders the page after the collection, the session or the unresolved scans have changed
    /// </summary>
    private void OnChanged()
    {
        InvokeAsync(() =>
                    {
                        OpenRequestedScan();
                        StateHasChanged();
                    });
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
        Queue.Changed += OnChanged;
        Session.ReceiptFailed += OnReceiptFailed;

        await Feedback.StartAsync();

        _hasFeedbackStarted = true;
    }

    /// <inheritdoc/>
    protected override void OnParametersSet()
    {
        OpenRequestedScan();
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
        Queue.Changed -= OnChanged;
        Session.ReceiptFailed -= OnReceiptFailed;

        _controlLock.Dispose();

        await Feedback.StopAsync();

        GC.SuppressFinalize(this);
    }

    #endregion // IAsyncDisposable
}