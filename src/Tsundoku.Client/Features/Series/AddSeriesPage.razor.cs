using System.Globalization;

using Microsoft.AspNetCore.Components;

using Tsundoku.Client.Features.AniList;
using Tsundoku.Client.Features.Sync;
using Tsundoku.Client.Infrastructure.Connectivity;
using Tsundoku.Client.Infrastructure.Localization;
using Tsundoku.Shared.Features.AniList;
using Tsundoku.Shared.Features.Series;
using Tsundoku.Shared.Features.Sync;
using Tsundoku.Shared.Localization;

namespace Tsundoku.Client.Features.Series;

/// <summary>
/// Adds a series found on AniList with its first edition and volumes to the collection
/// </summary>
/// <remarks>
/// Nothing is stored before the user creates the series, which stores the cover first and then sends all commands at once.
/// </remarks>
public partial class AddSeriesPage : IDisposable
{
    #region Fields

    /// <summary>
    /// Entered search text
    /// </summary>
    private string? _query;

    /// <summary>
    /// Outcome of the last search, or <see langword="null"/> before the first one
    /// </summary>
    private AniListSearchStatus? _searchStatus;

    /// <summary>
    /// Search results that can be selected
    /// </summary>
    private IReadOnlyList<AniListMediaResponse> _results = [];

    /// <summary>
    /// Selected search result, or <see langword="null"/> while the search is shown
    /// </summary>
    private AniListMediaResponse? _selected;

    /// <summary>
    /// Entered values of the edition
    /// </summary>
    private AddSeriesInput _input = new();

    /// <summary>
    /// Whether the errors of the entered values are shown
    /// </summary>
    private bool _isValidated;

    /// <summary>
    /// Identifier under which the cover of the selected series is stored
    /// </summary>
    private Guid _coverImageId;

    /// <summary>
    /// Commands the server did not answer, or <see langword="null"/> if there are none
    /// </summary>
    /// <remarks>
    /// The same instances have to be sent again, so that the server recognizes the ones it has already applied.
    /// </remarks>
    private IReadOnlyList<SyncCommand>? _unconfirmedCommands;

    /// <summary>
    /// Reason why the last attempt did not succeed
    /// </summary>
    private AddSeriesProblem _problem;

    /// <summary>
    /// Identifier of the partly created series
    /// </summary>
    private Guid _createdSeriesId;

    /// <summary>
    /// Whether a request is in progress
    /// </summary>
    private bool _isBusy;

    /// <summary>
    /// Whether the user has left the page
    /// </summary>
    private bool _isDisposed;

    #endregion // Fields

    #region Properties

    /// <summary>
    /// Searches AniList and stores the cover
    /// </summary>
    [Inject]
    public required AniListSearchClient SearchClient { get; set; }

    /// <summary>
    /// Collection, which shows whether a series already exists
    /// </summary>
    [Inject]
    public required CollectionStore Store { get; set; }

    /// <summary>
    /// Creates the series
    /// </summary>
    [Inject]
    public required CommandDispatcher Dispatcher { get; set; }

    /// <summary>
    /// Knows whether the device is online
    /// </summary>
    [Inject]
    public required ConnectivityService Connectivity { get; set; }

    /// <summary>
    /// Provides the language preselected for the edition
    /// </summary>
    [Inject]
    public required CultureService CultureService { get; set; }

    /// <summary>
    /// Opens the series
    /// </summary>
    [Inject]
    public required NavigationManager Navigation { get; set; }

    /// <summary>
    /// Whether the page can be operated
    /// </summary>
    private bool CanInteract => _isBusy == false && Connectivity.IsOnline;

    /// <summary>
    /// Text of the button that starts or repeats the creation
    /// </summary>
    private string SubmitText
    {
        get
        {
            if (_isBusy)
            {
                return L["AddSeries.Creating"];
            }

            return _problem is AddSeriesProblem.ConnectionFailed or AddSeriesProblem.CoverUnavailable or AddSeriesProblem.Unconfirmed
                       ? L["Common.TryAgain"]
                       : L["AddSeries.Create"];
        }
    }

    /// <summary>
    /// Text describing why the last attempt did not succeed, or <see langword="null"/> if there is nothing to describe below the form
    /// </summary>
    private string? ProblemText => _problem switch
                                   {
                                       AddSeriesProblem.ConnectionFailed => L["AddSeries.ConnectionFailed"].Value,
                                       AddSeriesProblem.CoverUnavailable => L["AddSeries.CoverUnavailable"].Value,
                                       AddSeriesProblem.Unconfirmed => L["AddSeries.CreateUnconfirmed"].Value,
                                       AddSeriesProblem.NotCreated => L["AddSeries.NotCreated"].Value,
                                       AddSeriesProblem.AlreadyExists => L["AddSeries.AlreadyExists"].Value,
                                       _ => null
                                   };

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Searches AniList for the entered text
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task SearchAsync()
    {
        if (CanInteract == false || string.IsNullOrWhiteSpace(_query))
        {
            return;
        }

        _isBusy = true;

        try
        {
            var result = await SearchClient.SearchAsync(_query.Trim());

            // A series needs a title, so a result without one could not be created.
            _results = result.Media
                             .Where(media => AddSeriesCommands.GetMainTitle(media) != null)
                             .ToList();
            _searchStatus = result.Status;
        }
        finally
        {
            _isBusy = false;
        }
    }

    /// <summary>
    /// Opens the series of a search result if it is already part of the collection; otherwise shows the form of its first edition
    /// </summary>
    /// <param name="media">Search result</param>
    private void Select(AniListMediaResponse media)
    {
        if (CanInteract == false)
        {
            return;
        }

        if (Store.FindSeriesByAniListMediaId(media.Id) is { } existing)
        {
            OpenSeries(existing.Id);

            return;
        }

        _selected = media;
        _input = new AddSeriesInput
                 {
                     Language = CultureService.CurrentCulture == SupportedCultures.German
                                    ? EditionLanguage.De
                                    : EditionLanguage.En,
                     VolumeCount = media.VolumeCount?.ToString(CultureInfo.InvariantCulture)
                 };
        _isValidated = false;
        _coverImageId = Guid.CreateVersion7();
        _problem = AddSeriesProblem.None;
    }

    /// <summary>
    /// Returns to the search results
    /// </summary>
    private void ChooseOther()
    {
        // Unconfirmed commands must not get lost, because repeating them is the only way to complete the series.
        if (CanInteract && _unconfirmedCommands == null)
        {
            _selected = null;
        }
    }

    /// <summary>
    /// Creates the series with its edition and volumes, or repeats the commands the server did not answer
    /// </summary>
    /// <param name="withCover">Whether the cover is stored and assigned; ignored if commands are repeated</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task CreateAsync(bool withCover)
    {
        if (CanInteract == false || _selected == null)
        {
            return;
        }

        _isBusy = true;
        _problem = AddSeriesProblem.None;

        try
        {
            var commands = _unconfirmedCommands ?? await PrepareAsync(_selected, withCover);

            if (commands != null)
            {
                await DispatchAsync(commands);
            }
        }
        finally
        {
            _isBusy = false;
        }
    }

    /// <summary>
    /// Checks the input, builds the commands and stores the cover they refer to
    /// </summary>
    /// <param name="media">Selected search result</param>
    /// <param name="withCover">Whether the cover is stored and assigned</param>
    /// <returns>The commands, or <see langword="null"/> if they must not be sent</returns>
    private async Task<IReadOnlyList<SyncCommand>?> PrepareAsync(AniListMediaResponse media, bool withCover)
    {
        _isValidated = true;

        if (_input.IsValid == false)
        {
            return null;
        }

        var coverImageUrl = withCover
                                ? media.CoverImageUrl
                                : null;
        var commands = AddSeriesCommands.Create(media, _input, coverImageUrl == null ? null : _coverImageId);

        // The server commits every command on its own, so one invalid command would leave an incomplete series behind.
        if (commands.Any(command => SyncCommandValidator.Validate(command) != null))
        {
            _problem = AddSeriesProblem.NotCreated;

            return null;
        }

        return coverImageUrl == null || await StoreCoverAsync(coverImageUrl)
                   ? commands
                   : null;
    }

    /// <summary>
    /// Stores the cover of the selected series
    /// </summary>
    /// <param name="coverImageUrl">Path of the cover returned by the search</param>
    /// <returns><see langword="true"/> if the cover is stored</returns>
    private async Task<bool> StoreCoverAsync(string coverImageUrl)
    {
        switch (await SearchClient.StoreCoverAsync(coverImageUrl, _coverImageId))
        {
            case CoverStoreStatus.Stored:
                {
                    return true;
                }

            case CoverStoreStatus.Unavailable:
                {
                    // An identifier the server refused once would be refused again.
                    _coverImageId = Guid.CreateVersion7();
                    _problem = AddSeriesProblem.CoverUnavailable;

                    return false;
                }

            default:
                {
                    _problem = AddSeriesProblem.ConnectionFailed;

                    return false;
                }
        }
    }

    /// <summary>
    /// Sends the commands and opens the series if it was created completely
    /// </summary>
    /// <param name="commands">Commands, the first of which creates the series</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task DispatchAsync(IReadOnlyList<SyncCommand> commands)
    {
        var results = await Dispatcher.DispatchAsync(commands);

        if (results == null)
        {
            _unconfirmedCommands = commands;
            _problem = AddSeriesProblem.Unconfirmed;

            return;
        }

        // The server evaluates rejected commands again, so repeating them would fail for the same reason.
        _unconfirmedCommands = null;

        var seriesId = commands[0].EntityId;

        if (results[0].Error == SyncCommandError.DuplicateAniListMediaId)
        {
            OpenExistingSeries();
        }
        else if (Store.FindSeries(seriesId) == null)
        {
            if (results[0].Error == SyncCommandError.CoverNotFound)
            {
                _coverImageId = Guid.CreateVersion7();
            }

            _problem = AddSeriesProblem.NotCreated;
        }
        else if (results.Any(result => result.Status == SyncCommandStatus.Rejected))
        {
            _createdSeriesId = seriesId;
            _problem = AddSeriesProblem.PartlyCreated;
        }
        else
        {
            OpenSeries(seriesId);
        }
    }

    /// <summary>
    /// Opens the series another user has added in the meantime, or reports it if it has not been received yet
    /// </summary>
    private void OpenExistingSeries()
    {
        if (_selected != null && Store.FindSeriesByAniListMediaId(_selected.Id) is { } existing)
        {
            OpenSeries(existing.Id);
        }
        else
        {
            _problem = AddSeriesProblem.AlreadyExists;
        }
    }

    /// <summary>
    /// Opens a series unless the user has already left the page
    /// </summary>
    /// <param name="id">Identifier of the series</param>
    private void OpenSeries(Guid id)
    {
        if (_isDisposed == false)
        {
            Navigation.NavigateTo($"series/{id}");
        }
    }

    /// <summary>
    /// Renders the page after the connection was lost or has returned
    /// </summary>
    private void OnConnectivityChanged()
    {
        InvokeAsync(StateHasChanged);
    }

    #endregion // Methods

    #region ComponentBase

    /// <inheritdoc/>
    protected override void OnInitialized()
    {
        Connectivity.Changed += OnConnectivityChanged;
    }

    #endregion // ComponentBase

    #region IDisposable

    /// <inheritdoc/>
    public void Dispose()
    {
        _isDisposed = true;

        Connectivity.Changed -= OnConnectivityChanged;

        GC.SuppressFinalize(this);
    }

    #endregion // IDisposable
}