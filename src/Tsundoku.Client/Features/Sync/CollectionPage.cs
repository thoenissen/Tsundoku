using Microsoft.AspNetCore.Components;

using Tsundoku.Shared.Features.Sync;

namespace Tsundoku.Client.Features.Sync;

/// <summary>
/// Page that shows or creates an entity of the collection and changes it
/// </summary>
/// <remarks>
/// The page sends one change at a time and none while an earlier one is unanswered. Leaving the page or showing another entity ends the
/// visit, which only suppresses the outcome of a change: the change itself is always sent.
/// </remarks>
public abstract class CollectionPage : ComponentBase, IDisposable
{
    #region Fields

    /// <summary>
    /// Time for which commands are locked after the controls have been replaced, which is longer than the pause between the taps of a
    /// double tap
    /// </summary>
    private static readonly TimeSpan _lockDuration = TimeSpan.FromSeconds(1);

    /// <summary>
    /// Ends the lock when the page is closed
    /// </summary>
    private readonly CancellationTokenSource _closed = new();

    /// <summary>
    /// Identifier of the entity the state of the page belongs to
    /// </summary>
    private Guid _shownId;

    /// <summary>
    /// Marks the time in which the same entity is shown, so that the outcome of an earlier request can be ignored
    /// </summary>
    private object _visit = new();

    /// <summary>
    /// Commands the server did not answer, or <see langword="null"/> if there are none
    /// </summary>
    /// <remarks>
    /// The same instances have to be sent again, so that the server recognizes the ones it has already applied. New commands would add
    /// volumes twice, because the server accepts several volumes with the same number.
    /// </remarks>
    private IReadOnlyList<SyncCommand>? _unconfirmedCommands;

    /// <summary>
    /// State of the page that decided which controls were rendered last, or <see langword="null"/> before the first rendering
    /// </summary>
    private object? _renderedControls;

    /// <summary>
    /// Marks the running lock, or <see langword="null"/> if commands are not locked
    /// </summary>
    private object? _lock;

    #endregion // Fields

    #region Properties

    /// <summary>
    /// Collection containing the entity
    /// </summary>
    [Inject]
    public required CollectionStore Store { get; set; }

    /// <summary>
    /// Changes the collection
    /// </summary>
    [Inject]
    public required CommandDispatcher Dispatcher { get; set; }

    /// <summary>
    /// Measures the lock
    /// </summary>
    [Inject]
    public required TimeProvider TimeProvider { get; set; }

    /// <summary>
    /// Opens other pages and loads the application again
    /// </summary>
    [Inject]
    public required NavigationManager Navigation { get; set; }

    /// <summary>
    /// Whether a request is in progress
    /// </summary>
    protected bool IsBusy { get; private set; }

    /// <summary>
    /// Whether new commands can be sent
    /// </summary>
    protected bool CanSubmit => IsBusy == false && _unconfirmedCommands == null;

    /// <summary>
    /// Whether commands are locked, because the controls have just been replaced
    /// </summary>
    /// <remarks>
    /// Controls are replaced in place, so a button can appear under the finger that caused the change. Without the lock, the second tap
    /// of a double tap would send a command the user has not chosen.
    /// </remarks>
    protected bool IsLocked => _lock != null || GetControls().Equals(_renderedControls) == false;

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Gets the state of the page that decides which controls are shown
    /// </summary>
    /// <returns>The state, which can be compared with another one</returns>
    protected abstract object GetControls();

    /// <summary>
    /// Shows a step of a change, which is only called while the entity is shown for which the change was started
    /// </summary>
    /// <param name="outcome">Step</param>
    /// <param name="commands">Commands of the change; empty for <see cref="SubmissionOutcome.Started"/></param>
    /// <param name="results">Results of the commands; empty unless the step is <see cref="SubmissionOutcome.Answered"/></param>
    protected abstract void ShowOutcome(SubmissionOutcome outcome, IReadOnlyList<SyncCommand> commands, IReadOnlyList<SyncCommandResult> results);

    /// <summary>
    /// Starts a new visit if another entity is shown
    /// </summary>
    /// <param name="id">Identifier of the entity to show</param>
    /// <returns><see langword="true"/> if another entity is shown, so the page has to reset its own state as well</returns>
    /// <remarks>
    /// The component is kept when the user moves between two entities in the history of the browser.
    /// </remarks>
    protected bool StartVisit(Guid id)
    {
        if (_shownId == id)
        {
            return false;
        }

        _shownId = id;
        _visit = new object();
        _unconfirmedCommands = null;
        IsBusy = false;

        return true;
    }

    /// <summary>
    /// Checks and sends new commands unless others are running or unanswered or the controls have just been replaced
    /// </summary>
    /// <param name="commands">Commands</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    protected async Task SubmitAsync(IReadOnlyList<SyncCommand> commands)
    {
        // A second tap can arrive before the controls are rendered as disabled.
        if (CanSubmit == false || IsLocked)
        {
            return;
        }

        if (AreValid(commands) == false)
        {
            ShowOutcome(SubmissionOutcome.Invalid, commands, []);

            return;
        }

        await RunAsync(visit => SendAsync(visit, commands));
    }

    /// <summary>
    /// Prepares commands, for example by uploading an image, and sends them, unless others are running or unanswered
    /// </summary>
    /// <param name="prepare">
    /// Creates the commands, or returns <see langword="null"/> to send nothing. It may finish after the visit has ended, so it must not
    /// use the state of the page.
    /// </param>
    /// <param name="showFailure">Shows that there are no commands; not called if the visit has ended</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    /// <remarks>
    /// The lock is not regarded, because choosing a file is not a tap that could be the second one of a double tap. A page that starts a
    /// preparation with a tap has to check <see cref="IsLocked"/> itself.
    /// </remarks>
    protected async Task PrepareAndSubmitAsync(Func<Task<IReadOnlyList<SyncCommand>?>> prepare, Action showFailure)
    {
        if (CanSubmit == false)
        {
            return;
        }

        await RunAsync(async visit =>
                       {
                           var commands = await prepare();

                           if (commands != null && AreValid(commands))
                           {
                               await SendAsync(visit, commands);
                           }
                           else if (visit == _visit)
                           {
                               if (commands == null)
                               {
                                   showFailure();
                               }
                               else
                               {
                                   ShowOutcome(SubmissionOutcome.Invalid, commands, []);
                               }
                           }
                       });
    }

    /// <summary>
    /// Sends the commands the server did not answer again
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    protected async Task RetryAsync()
    {
        if (IsBusy == false && _unconfirmedCommands is { } commands)
        {
            await RunAsync(visit => SendAsync(visit, commands));
        }
    }

    /// <summary>
    /// Loads the application again, which repeats the failed load of the collection
    /// </summary>
    protected void Reload()
    {
        Navigation.Refresh(true);
    }

    /// <summary>
    /// Checks commands before any of them is sent
    /// </summary>
    /// <param name="commands">Commands</param>
    /// <returns><see langword="true"/> if all commands are valid</returns>
    /// <remarks>
    /// The server commits every command on its own, so one invalid command would leave an incomplete change behind.
    /// </remarks>
    private static bool AreValid(IReadOnlyList<SyncCommand> commands)
    {
        return commands.All(command => SyncCommandValidator.Validate(command) == null);
    }

    /// <summary>
    /// Runs a change and prevents further ones in the meantime
    /// </summary>
    /// <param name="change">Runs the change for the visit in which it was started</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task RunAsync(Func<object, Task> change)
    {
        var visit = _visit;

        IsBusy = true;

        ShowOutcome(SubmissionOutcome.Started, [], []);

        try
        {
            await change(visit);
        }
        finally
        {
            if (visit == _visit)
            {
                IsBusy = false;
            }
        }
    }

    /// <summary>
    /// Sends commands and shows the outcome unless the visit has ended
    /// </summary>
    /// <param name="visit">Visit in which the change was started</param>
    /// <param name="commands">Commands</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task SendAsync(object visit, IReadOnlyList<SyncCommand> commands)
    {
        var results = await Dispatcher.DispatchAsync(commands);

        if (visit != _visit)
        {
            return;
        }

        if (results == null)
        {
            _unconfirmedCommands = commands;

            ShowOutcome(SubmissionOutcome.Unanswered, commands, []);
        }
        else
        {
            _unconfirmedCommands = null;

            ShowOutcome(SubmissionOutcome.Answered, commands, results);
        }
    }

    /// <summary>
    /// Renders the page after the collection has changed
    /// </summary>
    private void OnCollectionChanged()
    {
        InvokeAsync(StateHasChanged);
    }

    #endregion // Methods

    #region ComponentBase

    /// <inheritdoc/>
    protected override void OnInitialized()
    {
        Store.Changed += OnCollectionChanged;
    }

    /// <inheritdoc/>
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        var controls = GetControls();

        if (controls.Equals(_renderedControls))
        {
            return;
        }

        var currentLock = new object();

        _renderedControls = controls;
        _lock = currentLock;

        // The lock starts after the rendering, because rendering many volumes can take longer than a double tap.
        try
        {
            await Task.Delay(_lockDuration, TimeProvider, _closed.Token);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        // The controls may have been replaced again in the meantime, which has started another lock.
        if (_lock == currentLock)
        {
            _lock = null;

            StateHasChanged();
        }
    }

    #endregion // ComponentBase

    #region IDisposable

    /// <inheritdoc/>
    public void Dispose()
    {
        Store.Changed -= OnCollectionChanged;

        _visit = new object();

        _closed.Cancel();
        _closed.Dispose();

        GC.SuppressFinalize(this);
    }

    #endregion // IDisposable
}