using System.Globalization;

using Microsoft.AspNetCore.Components;

using Tsundoku.Client.Components;
using Tsundoku.Client.Features.Metadata;
using Tsundoku.Client.Features.Sync;
using Tsundoku.Client.Features.Volumes;
using Tsundoku.Client.Infrastructure.Connectivity;
using Tsundoku.Shared.Features.Metadata;
using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Client.Features.Scan;

/// <summary>
/// Looks up a scanned ISBN no volume has and lets the user confirm or choose the volume that gets it
/// </summary>
/// <remarks>
/// An instance belongs to one ISBN, so the page has to use the ISBN as key. The state of the scan is shown by <see cref="ReceiveResultCard"/>,
/// except for the reason of a rejected assignment, which has to be visible after a tap on the button of the form.
/// </remarks>
public partial class IsbnAssignment : IDisposable
{
    #region Constants

    /// <summary>
    /// Value of the entry that creates a volume
    /// </summary>
    private const string NewVolumeChoice = "new";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Ends the lookup when the component is removed
    /// </summary>
    private readonly CancellationTokenSource _closed = new();

    /// <summary>
    /// Heading, which gets the focus when the user opens a scan of the list
    /// </summary>
    private ElementReference _heading;

    /// <summary>
    /// Reason of a rejected assignment, which gets the focus when it appears
    /// </summary>
    private ElementReference _rejection;

    /// <summary>
    /// Whether the last rendering has shown the reason of a rejected assignment
    /// </summary>
    private bool _wasRejected;

    /// <summary>
    /// State that decided where the controls were rendered last, or <see langword="null"/> before the first rendering
    /// </summary>
    private object? _renderedLayout;

    /// <summary>
    /// Whether the lookup is running
    /// </summary>
    private bool _isLookingUp;

    /// <summary>
    /// Result of the last lookup, or <see langword="null"/> if none has finished
    /// </summary>
    private IsbnLookupResult? _lookup;

    /// <summary>
    /// Whether the cover could not be loaded
    /// </summary>
    private bool _isCoverHidden;

    /// <summary>
    /// Entered search for a series
    /// </summary>
    private string? _search;

    /// <summary>
    /// Offered editions, or <see langword="null"/> if they have to be determined again
    /// </summary>
    private IReadOnlyList<EditionCandidate>? _candidates;

    /// <summary>
    /// Identifier of the selected edition
    /// </summary>
    private Guid? _editionId;

    /// <summary>
    /// Identifier of the selected volume
    /// </summary>
    private Guid? _volumeId;

    /// <summary>
    /// Whether a new volume should be created
    /// </summary>
    private bool _isNewVolume;

    /// <summary>
    /// Entered number of the new volume
    /// </summary>
    private string? _number;

    #endregion // Fields

    #region Properties

    /// <summary>
    /// Scanned ISBN
    /// </summary>
    [Parameter]
    [EditorRequired]
    public required string Isbn { get; set; }

    /// <summary>
    /// Whether the buttons are locked for a moment, because a change has moved them
    /// </summary>
    [Parameter]
    public bool IsLocked { get; set; }

    /// <summary>
    /// Whether the heading gets the focus when the component appears
    /// </summary>
    [Parameter]
    public bool IsFocused { get; set; }

    /// <summary>
    /// Raised after the height of the component may have changed, which moves the controls of the whole page
    /// </summary>
    [Parameter]
    public EventCallback OnLayoutChanged { get; set; }

    /// <summary>
    /// Raised with the ISBN when the user dismisses the scan
    /// </summary>
    [Parameter]
    public EventCallback<string> OnDismissed { get; set; }

    /// <summary>
    /// Raised with the ISBN when the user postpones the assignment
    /// </summary>
    [Parameter]
    public EventCallback<string> OnClosed { get; set; }

    /// <summary>
    /// Raised with the ISBN when the user sends a rejected scan again
    /// </summary>
    [Parameter]
    public EventCallback<string> OnRetried { get; set; }

    /// <summary>
    /// Collection containing the volumes
    /// </summary>
    [Inject]
    public required CollectionStore Store { get; set; }

    /// <summary>
    /// Local state of the scans
    /// </summary>
    [Inject]
    public required UnresolvedScanTracker Tracker { get; set; }

    /// <summary>
    /// Receives a volume that already has the ISBN
    /// </summary>
    [Inject]
    public required ScanSession Session { get; set; }

    /// <summary>
    /// Assigns the ISBN
    /// </summary>
    [Inject]
    public required VolumeAssigner Assigner { get; set; }

    /// <summary>
    /// Looks up the ISBN
    /// </summary>
    [Inject]
    public required MetadataClient MetadataClient { get; set; }

    /// <summary>
    /// Tells whether the lookup and the assignment are possible
    /// </summary>
    [Inject]
    public required ConnectivityService Connectivity { get; set; }

    /// <summary>
    /// Unresolved scan of the ISBN, or <see langword="null"/> if it was dismissed or resolved elsewhere
    /// </summary>
    private UnresolvedScanOverviewEntry? Entry => UnresolvedScanOverview.Find(Store, Tracker, Isbn);

    /// <summary>
    /// Volume that already has the ISBN
    /// </summary>
    private VolumeDto? Owner => Store.FindVolumeByIsbn(Isbn);

    /// <summary>
    /// Shown view
    /// </summary>
    private IsbnAssignmentView View
    {
        get
        {
            if (Entry?.State is UnresolvedScanState.Assigning or UnresolvedScanState.AssignmentWaiting)
            {
                return IsbnAssignmentView.Pending;
            }

            return Owner == null
                       ? IsbnAssignmentView.Form
                       : IsbnAssignmentView.Assigned;
        }
    }

    /// <summary>
    /// Whether the last assignment was rejected, so that the form is shown again with the reason
    /// </summary>
    private bool IsRejected => View == IsbnAssignmentView.Form && Tracker.Find(Isbn)?.Problem == UnresolvedScanProblem.AssignmentRejected;

    /// <summary>
    /// Volumes of the selected edition that have no ISBN
    /// </summary>
    private IReadOnlyList<VolumeDto> Volumes => _editionId is { } editionId
                                                    ? Store.GetVolumes(editionId).Where(volume => volume.Isbn == null).ToList()
                                                    : [];

    /// <summary>
    /// Selected volume, or <see langword="null"/> if none is selected or it has got an ISBN in the meantime
    /// </summary>
    private VolumeDto? SelectedVolume => Volumes.FirstOrDefault(volume => volume.Id == _volumeId);

    /// <summary>
    /// Value of the selected entry in the list of the volumes
    /// </summary>
    private string VolumeChoice => _isNewVolume
                                       ? NewVolumeChoice
                                       : SelectedVolume?.Id.ToString() ?? string.Empty;

    /// <summary>
    /// Number of the new volume, or <see langword="null"/> if the entered text is no number of 0 or more
    /// </summary>
    private decimal? Number => VolumeText.ParseNumber(_number);

    /// <summary>
    /// Whether the looked-up volume is part of the selected edition, but with another ISBN
    /// </summary>
    private bool HasOtherIsbn => _editionId is { } editionId
                                 && VolumeProposals.FindVolume(Store, editionId, _lookup?.Metadata?.VolumeNumber).HasOtherIsbn;

    /// <summary>
    /// Whether the selected volume has no cover and gets the one of the lookup
    /// </summary>
    /// <remarks>
    /// A cover the browser could not load is not on the screen, so the user cannot confirm it. A chosen cover that is not uploaded yet counts
    /// as a cover, because the one of the lookup would otherwise replace it.
    /// </remarks>
    private bool OffersCover => _isNewVolume == false
                                && SelectedVolume is { CoverImageId: null } volume
                                && Store.HasWaitingCover(volume.Id) == false
                                && _lookup?.Metadata?.CoverImageUrl != null
                                && _isCoverHidden == false;

    /// <summary>
    /// Release date of the lookup the selected volume gets, or <see langword="null"/> if the volume has one or the source does not know the day
    /// </summary>
    private DateOnly? OfferedReleaseDate => _isNewVolume == false && SelectedVolume is { ReleaseDate: null }
                                                ? VolumeAssigner.GetFullDate(_lookup?.Metadata?.ReleaseDate)
                                                : null;

    /// <summary>
    /// Text that tells what the selected volume gets besides the ISBN, or <see langword="null"/> if it gets nothing else
    /// </summary>
    private string? OfferText => (OffersCover, OfferedReleaseDate != null) switch
                                 {
                                     (true, true) => L["IsbnAssignment.AddsCoverAndReleaseDate"].Value,
                                     (true, false) => L["IsbnAssignment.AddsCover"].Value,
                                     (false, true) => L["IsbnAssignment.AddsReleaseDate"].Value,
                                     _ => null
                                 };

    /// <summary>
    /// Whether the selection can be confirmed
    /// </summary>
    private bool CanSubmit => IsLocked == false
                              && Connectivity.IsOnline
                              && (_isNewVolume
                                      ? _editionId != null && Number != null
                                      : SelectedVolume != null);

    /// <summary>
    /// Text of the button that confirms the selection, which tells what happens to the volume
    /// </summary>
    private string SubmitText
    {
        get
        {
            if (_isNewVolume)
            {
                return L["IsbnAssignment.CreateAndReceive"];
            }

            return SelectedVolume?.Status == VolumeStatus.Received
                       ? L["IsbnAssignment.AssignOnly"]
                       : L["IsbnAssignment.AssignAndReceive"];
        }
    }

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Formats the number of a volume
    /// </summary>
    /// <param name="number">Number</param>
    /// <returns>The text, which is empty if the number is unknown</returns>
    private static string FormatNumber(decimal? number)
    {
        return number == null
                   ? string.Empty
                   : VolumeText.FormatNumber(number.Value, CultureInfo.CurrentCulture);
    }

    /// <summary>
    /// Formats a release date as far as it is known
    /// </summary>
    /// <param name="date">Release date</param>
    /// <returns>The date, the month with the year, or only the year</returns>
    private static string FormatReleaseDate(MetadataReleaseDate date)
    {
        if (date.Month is not { } month)
        {
            return date.Year.ToString(CultureInfo.InvariantCulture);
        }

        return date.Day is { } day
                   ? ValueText.FormatDate(new DateOnly(date.Year, month, day))
                   : new DateOnly(date.Year, month, 1).ToString("Y", CultureInfo.CurrentCulture);
    }

    /// <summary>
    /// Gets the title of the looked-up volume
    /// </summary>
    /// <param name="metadata">Result of the lookup</param>
    /// <returns>The title of the series, if it is known, followed by the number and the title of the volume</returns>
    private string GetTitle(IsbnMetadataResponse metadata)
    {
        var parts = new List<string>();

        if (metadata.SeriesTitle != null)
        {
            parts.Add(metadata.SeriesTitle);
        }

        if (metadata.VolumeNumber != null)
        {
            parts.Add(L["VolumeDetail.Title", FormatNumber(metadata.VolumeNumber)]);
        }

        if (metadata.Title != metadata.SeriesTitle)
        {
            parts.Add(metadata.Title);
        }

        return string.Join(" – ", parts);
    }

    /// <summary>
    /// Gets the text of an edition, which tells the manga and the light novel with the same title apart
    /// </summary>
    /// <param name="candidate">Edition with its series</param>
    /// <returns>The text, which starts with the type, because a phone cuts off the end of a long one</returns>
    private string GetText(EditionCandidate candidate)
    {
        var text = $"{L[$"SeriesType.{candidate.Series.Type}"]}: {candidate.Series.TitleRomaji} – {candidate.Edition.Name}";

        return string.IsNullOrWhiteSpace(candidate.Edition.Publisher)
                   ? text
                   : $"{text} ({candidate.Edition.Publisher})";
    }

    /// <summary>
    /// Gets the text of a volume
    /// </summary>
    /// <param name="volume">Volume</param>
    /// <returns>The number, the label if there is one, and the status</returns>
    private string GetText(VolumeDto volume)
    {
        var text = L["VolumeDetail.Title", FormatNumber(volume.Number)].Value;

        if (string.IsNullOrWhiteSpace(volume.Label) == false)
        {
            text = $"{text}, {volume.Label}";
        }

        return $"{text} – {L[$"VolumeStatus.{volume.Status}"]}";
    }

    /// <summary>
    /// Gets the offered editions: the ones that match the search, or without a search the ones that match the lookup
    /// </summary>
    /// <returns>The editions, starting with the best match</returns>
    /// <remarks>
    /// They are kept until the search or the collection changes, because every rendering needs them.
    /// </remarks>
    private IReadOnlyList<EditionCandidate> GetCandidates()
    {
        if (_candidates == null)
        {
            if (string.IsNullOrWhiteSpace(_search) == false)
            {
                _candidates = VolumeProposals.Search(Store, _search);
            }
            else
            {
                _candidates = _lookup?.Metadata is { } metadata
                                  ? VolumeProposals.FindCandidates(Store, metadata)
                                  : [];
            }
        }

        return _candidates;
    }

    /// <summary>
    /// Starts the first lookup as soon as it is needed and possible
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private Task StartLookupAsync()
    {
        return _lookup == null && View == IsbnAssignmentView.Form && Connectivity.IsOnline
                   ? LookUpAsync()
                   : Task.CompletedTask;
    }

    /// <summary>
    /// Looks up the ISBN and preselects what is unambiguous, unless the user has already started to choose
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task LookUpAsync()
    {
        if (_isLookingUp)
        {
            return;
        }

        _isLookingUp = true;
        _lookup = null;
        _isCoverHidden = false;

        try
        {
            _lookup = await MetadataClient.LookupAsync(Isbn, _closed.Token);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        _isLookingUp = false;
        _candidates = null;

        if (_editionId == null
            && string.IsNullOrWhiteSpace(_search)
            && _lookup.Metadata is { } metadata
            && VolumeProposals.FindEdition(Store, Isbn, metadata) is { } edition)
        {
            SelectEdition(edition.Id);
        }
    }

    /// <summary>
    /// Shows the editions matching a search and removes the selection if it is not one of them
    /// </summary>
    /// <param name="search">Entered text</param>
    private void Search(string? search)
    {
        _search = search;
        _candidates = null;

        if (GetCandidates().Any(candidate => candidate.Edition.Id == _editionId) == false)
        {
            SelectEdition((Guid?)null);
        }
    }

    /// <summary>
    /// Selects the edition of an entry
    /// </summary>
    /// <param name="value">Value of the entry</param>
    private void SelectEdition(string? value)
    {
        SelectEdition(Guid.TryParse(value, out var id) ? id : (Guid?)null);
    }

    /// <summary>
    /// Selects an edition and the volume proposed for it
    /// </summary>
    /// <param name="id">Identifier of the edition, or <see langword="null"/> to remove the selection</param>
    private void SelectEdition(Guid? id)
    {
        var number = _lookup?.Metadata?.VolumeNumber;
        var proposal = id == null
                           ? new VolumeProposal()
                           : VolumeProposals.FindVolume(Store, id.Value, number);

        _editionId = id;
        _volumeId = proposal.VolumeId;
        _isNewVolume = proposal.IsNewVolume;
        _number = FormatNumber(number);
    }

    /// <summary>
    /// Selects the volume of an entry or a new one
    /// </summary>
    /// <param name="value">Value of the entry</param>
    private void SelectVolume(string? value)
    {
        _isNewVolume = value == NewVolumeChoice;
        _volumeId = Guid.TryParse(value, out var id)
                        ? id
                        : null;
    }

    /// <summary>
    /// Hides the cover if it cannot be loaded
    /// </summary>
    private void HideCover()
    {
        _isCoverHidden = true;
    }

    /// <summary>
    /// Assigns the ISBN to the selected volume, which also gets what the form announces, or creates the volume
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task SubmitAsync()
    {
        // The form can also be submitted with the keyboard, and a second tap can arrive before the button is rendered as disabled.
        if (CanSubmit == false || View != IsbnAssignmentView.Form)
        {
            return;
        }

        if (_isNewVolume && _editionId is { } editionId && Number is { } number)
        {
            await Assigner.CreateAsync(Isbn, editionId, number, _lookup?.Metadata);
        }
        else if (SelectedVolume is { } volume)
        {
            await Assigner.AssignAsync(Isbn, volume, OffersCover, OfferedReleaseDate);
        }
    }

    /// <summary>
    /// Receives the volume that already has the ISBN, which also resolves the scan
    /// </summary>
    private void Receive()
    {
        if (IsLocked == false)
        {
            Session.Receive(Isbn);
        }
    }

    /// <summary>
    /// Resolves the scan without changing the volume that already has the ISBN
    /// </summary>
    /// <param name="owner">Volume with the ISBN</param>
    private void Remove(VolumeDto owner)
    {
        if (IsLocked == false)
        {
            _ = Tracker.ResolveAsync(Isbn, owner.Id);

            Session.Close(Isbn);
        }
    }

    /// <summary>
    /// Shows the changed collection, whose editions have to be determined again
    /// </summary>
    private void OnStoreChanged()
    {
        _candidates = null;

        OnChanged();
    }

    /// <summary>
    /// Shows the changed state of the scan or the connection, which can make the lookup necessary or possible
    /// </summary>
    /// <remarks>
    /// Rendering the page is not enough: it does not render this component again as long as its parameters stay the same.
    /// </remarks>
    private void OnChanged()
    {
        InvokeAsync(async () =>
                    {
                        var lookup = StartLookupAsync();

                        StateHasChanged();

                        if (lookup.IsCompleted == false)
                        {
                            await lookup;

                            StateHasChanged();
                        }
                    });
    }

    /// <summary>
    /// Gets the state that decides about the height of the component and the places of its controls
    /// </summary>
    /// <returns>The state, which can be compared with another one</returns>
    private object GetLayout()
    {
        return (View, Entry?.State, Owner?.Status, _isLookingUp, _lookup, Connectivity.IsOnline, _editionId, (_isNewVolume, HasOtherIsbn, GetCandidates().Count == 0, Number == null, IsRejected, OffersCover, OfferedReleaseDate != null));
    }

    #endregion // Methods

    #region ComponentBase

    /// <inheritdoc/>
    protected override void OnInitialized()
    {
        Store.Changed += OnStoreChanged;
        Tracker.Changed += OnChanged;
        Connectivity.Changed += OnChanged;
    }

    /// <inheritdoc/>
    protected override Task OnInitializedAsync()
    {
        return StartLookupAsync();
    }

    /// <inheritdoc/>
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        var layout = GetLayout();
        var hasChanged = _renderedLayout != null && layout.Equals(_renderedLayout) == false;

        _renderedLayout = layout;

        var isRejectionNew = IsRejected && _wasRejected == false;

        _wasRejected = IsRejected;

        if (firstRender)
        {
            if (IsFocused)
            {
                await _heading.FocusAsync();
            }
        }
        else if (isRejectionNew)
        {
            // The form was hidden while the assignment was running, so the browser may have scrolled. The focus brings the reason into view.
            await _rejection.FocusAsync();
        }

        if (hasChanged)
        {
            await OnLayoutChanged.InvokeAsync();
        }
    }

    #endregion // ComponentBase

    #region IDisposable

    /// <inheritdoc/>
    public void Dispose()
    {
        Store.Changed -= OnStoreChanged;
        Tracker.Changed -= OnChanged;
        Connectivity.Changed -= OnChanged;

        _closed.Cancel();
        _closed.Dispose();

        GC.SuppressFinalize(this);
    }

    #endregion // IDisposable
}