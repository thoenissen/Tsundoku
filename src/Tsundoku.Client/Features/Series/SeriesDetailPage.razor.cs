using Microsoft.AspNetCore.Components;

using Tsundoku.Client.Features.Sync;
using Tsundoku.Shared.Features.Series;
using Tsundoku.Shared.Features.Sync;
using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Client.Features.Series;

/// <summary>
/// Shows the editions of a series with their volumes and changes them
/// </summary>
/// <remarks>
/// The components of the page only raise events. The page sends all commands, so that it never sends new ones while others are unanswered.
/// </remarks>
public partial class SeriesDetailPage : IDisposable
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
    /// Identifiers of the selected volumes, which may include volumes deleted in the meantime
    /// </summary>
    private readonly HashSet<Guid> _selectedVolumeIds = [];

    /// <summary>
    /// Identifier of the series the state of the page belongs to
    /// </summary>
    private Guid _shownId;

    /// <summary>
    /// Marks the time in which the same series is shown, so that the outcome of an earlier request can be ignored
    /// </summary>
    private object _visit = new();

    /// <summary>
    /// Whether a tap on a volume selects it
    /// </summary>
    private bool _isSelecting;

    /// <summary>
    /// Last opened form
    /// </summary>
    private SeriesDetailEditor _editor;

    /// <summary>
    /// Identifier of the edition the form belongs to, or <see langword="null"/> if it belongs to the series
    /// </summary>
    private Guid? _editorEditionId;

    /// <summary>
    /// Commands the server did not answer, or <see langword="null"/> if there are none
    /// </summary>
    /// <remarks>
    /// The same instances have to be sent again, so that the server recognizes the ones it has already applied. New commands would add
    /// volumes twice, because the server accepts several volumes with the same number.
    /// </remarks>
    private IReadOnlyList<SyncCommand>? _unconfirmedCommands;

    /// <summary>
    /// Reason why the last change did not succeed
    /// </summary>
    private SeriesDetailProblem _problem;

    /// <summary>
    /// Whether a request is in progress
    /// </summary>
    private bool _isBusy;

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
    /// Identifier of the series
    /// </summary>
    [Parameter]
    public Guid Id { get; set; }

    /// <summary>
    /// Collection containing the series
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
    /// Loads the application again
    /// </summary>
    [Inject]
    public required NavigationManager Navigation { get; set; }

    /// <summary>
    /// Series, or <see langword="null"/> if it is not part of the collection
    /// </summary>
    private SeriesDto? Series => Store.FindSeries(Id);

    /// <summary>
    /// Titles shown in addition to the main title
    /// </summary>
    private IEnumerable<string> OtherTitles => new[] { Series?.TitleEnglish, Series?.TitleNative }.OfType<string>()
                                                                                                  .Where(title => string.IsNullOrWhiteSpace(title) == false && title != Series?.TitleRomaji)
                                                                                                  .Distinct(StringComparer.Ordinal);

    /// <summary>
    /// Editions of the series
    /// </summary>
    private IReadOnlyList<EditionDto> Editions => Store.GetEditions(Id);

    /// <summary>
    /// Volumes of all editions
    /// </summary>
    private IReadOnlyList<VolumeDto> Volumes => Editions.SelectMany(edition => Store.GetVolumes(edition.Id)).ToList();

    /// <summary>
    /// Selected volumes that still exist
    /// </summary>
    private IReadOnlyList<VolumeDto> SelectedVolumes => Volumes.Where(volume => _selectedVolumeIds.Contains(volume.Id)).ToList();

    /// <summary>
    /// Whether new commands can be sent
    /// </summary>
    private bool CanSubmit => _isBusy == false && _unconfirmedCommands == null;

    /// <summary>
    /// Whether commands are locked, because the controls have just been replaced
    /// </summary>
    /// <remarks>
    /// Controls are replaced in place, so a button can appear under the finger that caused the change. Without the lock, the second tap
    /// of a double tap would send a command the user has not chosen.
    /// </remarks>
    private bool IsLocked => _lock != null || GetControls().Equals(_renderedControls) == false;

    /// <summary>
    /// Text describing why the last change did not succeed, or <see langword="null"/> if there is nothing to describe
    /// </summary>
    private string? ProblemText => _problem switch
                                   {
                                       SeriesDetailProblem.NotSaved => L["SeriesDetail.NotSaved"].Value,
                                       SeriesDetailProblem.Unconfirmed => L["SeriesDetail.Unconfirmed"].Value,
                                       SeriesDetailProblem.Incomplete => L["SeriesDetail.Incomplete"].Value,
                                       _ => null
                                   };

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Gets the open form
    /// </summary>
    /// <returns>The form; the form of an edition another user has deleted counts as closed</returns>
    private SeriesDetailEditor GetOpenEditor()
    {
        return _editorEditionId is { } editionId && Store.FindEdition(editionId) == null
                   ? SeriesDetailEditor.None
                   : _editor;
    }

    /// <summary>
    /// Gets the open form of an edition
    /// </summary>
    /// <param name="edition">Edition</param>
    /// <returns>The form, or <see cref="SeriesDetailEditor.None"/> if the open form does not belong to the edition</returns>
    private SeriesDetailEditor GetEditor(EditionDto edition)
    {
        return _editorEditionId == edition.Id
                   ? GetOpenEditor()
                   : SeriesDetailEditor.None;
    }

    /// <summary>
    /// Checks whether the actions of the page and its editions are offered
    /// </summary>
    /// <returns><see langword="true"/> if no volumes are being selected and no form is open</returns>
    private bool HasActions()
    {
        return _isSelecting == false && GetOpenEditor() == SeriesDetailEditor.None;
    }

    /// <summary>
    /// Gets the state of the page that decides which controls are shown
    /// </summary>
    /// <returns>The state, which can be compared with another one</returns>
    /// <remarks>
    /// The volumes are not part of it, so that several volumes can be added with one tap each.
    /// </remarks>
    private object GetControls()
    {
        return (Id, Store.IsLoaded, Store.HasLoadFailed, Series != null, GetOpenEditor(), _editorEditionId, _isSelecting, _problem);
    }

    /// <summary>
    /// Opens a form
    /// </summary>
    /// <param name="editor">Form</param>
    /// <param name="editionId">Identifier of the edition the form belongs to, or <see langword="null"/> if it belongs to the series</param>
    private void OpenEditor(SeriesDetailEditor editor, Guid? editionId)
    {
        _editor = editor;
        _editorEditionId = editionId;
        _problem = SeriesDetailProblem.None;
    }

    /// <summary>
    /// Closes the open form
    /// </summary>
    private void CloseEditor()
    {
        OpenEditor(SeriesDetailEditor.None, null);
    }

    /// <summary>
    /// Lets a tap on a volume select it
    /// </summary>
    private void StartSelection()
    {
        _isSelecting = true;
        _problem = SeriesDetailProblem.None;
    }

    /// <summary>
    /// Lets a tap on a volume open it again
    /// </summary>
    private void EndSelection()
    {
        _isSelecting = false;
        _selectedVolumeIds.Clear();
    }

    /// <summary>
    /// Selects a volume, or deselects it if it is selected
    /// </summary>
    /// <param name="volumeId">Identifier of the volume</param>
    private void ToggleVolume(Guid volumeId)
    {
        if (_selectedVolumeIds.Add(volumeId) == false)
        {
            _selectedVolumeIds.Remove(volumeId);
        }
    }

    /// <summary>
    /// Selects all volumes of an edition in addition to the selected ones
    /// </summary>
    /// <param name="edition">Edition</param>
    private void SelectAll(EditionDto edition)
    {
        _selectedVolumeIds.UnionWith(Store.GetVolumes(edition.Id).Select(volume => volume.Id));
    }

    /// <summary>
    /// Changes the status of the selected volumes
    /// </summary>
    /// <param name="status">New status</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private Task SetStatusAsync(VolumeStatus status)
    {
        // Volumes that already have the status are included, because another user may have changed them without the change being received yet.
        return SubmitAsync(SelectedVolumes.Select(volume => new SetVolumeStatusCommand
                                                            {
                                                                EntityId = volume.Id,
                                                                BaseVersion = volume.Version,
                                                                Status = status
                                                            })
                                          .ToList());
    }

    /// <summary>
    /// Checks and sends new commands unless others are running or unanswered or the controls have just been replaced
    /// </summary>
    /// <param name="commands">Commands</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task SubmitAsync(IReadOnlyList<SyncCommand> commands)
    {
        // A second tap can arrive before the controls are rendered as disabled.
        if (CanSubmit == false || IsLocked)
        {
            return;
        }

        // The server commits every command on its own, so one invalid command would leave an incomplete change behind.
        if (commands.Any(command => SyncCommandValidator.Validate(command) != null))
        {
            _problem = SeriesDetailProblem.NotSaved;

            return;
        }

        await DispatchAsync(commands);
    }

    /// <summary>
    /// Sends the commands the server did not answer again
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task RetryAsync()
    {
        if (_isBusy == false && _unconfirmedCommands != null)
        {
            await DispatchAsync(_unconfirmedCommands);
        }
    }

    /// <summary>
    /// Sends commands, and closes the form and ends the selection as soon as the server has answered
    /// </summary>
    /// <param name="commands">Commands</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task DispatchAsync(IReadOnlyList<SyncCommand> commands)
    {
        var visit = _visit;

        _isBusy = true;
        _problem = SeriesDetailProblem.None;

        try
        {
            var results = await Dispatcher.DispatchAsync(commands);

            if (visit == _visit)
            {
                ShowOutcome(commands, results);
            }
        }
        finally
        {
            if (visit == _visit)
            {
                _isBusy = false;
            }
        }
    }

    /// <summary>
    /// Shows the outcome of a request
    /// </summary>
    /// <param name="commands">Sent commands</param>
    /// <param name="results">Results of the commands, or <see langword="null"/> if the server did not answer</param>
    private void ShowOutcome(IReadOnlyList<SyncCommand> commands, IReadOnlyList<SyncCommandResult>? results)
    {
        if (results == null)
        {
            _unconfirmedCommands = commands;
            _problem = SeriesDetailProblem.Unconfirmed;

            return;
        }

        _unconfirmedCommands = null;

        CloseEditor();
        EndSelection();

        if (results.Any(result => result.Status == SyncCommandStatus.Rejected))
        {
            _problem = SeriesDetailProblem.Incomplete;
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
    protected override void OnParametersSet()
    {
        if (_shownId == Id)
        {
            return;
        }

        // The component is kept when the user moves between two series in the history of the browser.
        _shownId = Id;
        _visit = new object();
        _unconfirmedCommands = null;
        _isBusy = false;

        CloseEditor();
        EndSelection();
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

        _closed.Cancel();
        _closed.Dispose();

        GC.SuppressFinalize(this);
    }

    #endregion // IDisposable
}