using Microsoft.AspNetCore.Components;

using Tsundoku.Client.Components;
using Tsundoku.Client.Features.AniList;
using Tsundoku.Client.Features.Progress;
using Tsundoku.Client.Features.Sync;
using Tsundoku.Client.Infrastructure.Connectivity;
using Tsundoku.Client.Infrastructure.Controls;
using Tsundoku.Shared.Features.AniList;

namespace Tsundoku.Client.Features.Settings;

/// <summary>
/// Links the signed-in user with an AniList account, shows the linked one and synchronizes its reading progress
/// </summary>
/// <remarks>
/// AniList returns the user to the settings page with the outcome in the query string. Anybody can create such an address, so the outcome
/// only selects a message, and a success is only shown if an account is linked.
/// </remarks>
public partial class AniListLinkSection : IDisposable
{
    #region Constants

    /// <summary>
    /// Start of the resource keys of the outcomes
    /// </summary>
    private const string OutcomePrefix = "AniListLink.Outcome.";

    /// <summary>
    /// Resource key of the message after the account was linked
    /// </summary>
    private const string LinkedMessage = OutcomePrefix + nameof(AniListLinkOutcome.Linked);

    /// <summary>
    /// Resource key of the message after the account could not be linked
    /// </summary>
    private const string FailedMessage = OutcomePrefix + nameof(AniListLinkOutcome.Failed);

    /// <summary>
    /// Resource key of the message after the link could not be removed
    /// </summary>
    private const string UnlinkFailedMessage = "AniListLink.UnlinkFailed";

    /// <summary>
    /// Start of the resource keys of the results of a synchronization
    /// </summary>
    private const string SyncPrefix = "AniListLink.Sync.";

    /// <summary>
    /// Resource key of the message after the reading progress was synchronized
    /// </summary>
    private const string SynchronizedMessage = SyncPrefix + nameof(ProgressSyncStatus.Synchronized);

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Locks the buttons that send a request for a moment after the controls have been replaced
    /// </summary>
    private readonly ControlLock _controlLock = new();

    /// <summary>
    /// Link of the user, or <see langword="null"/> as long as it is not loaded
    /// </summary>
    private AniListLinkResponse? _link;

    /// <summary>
    /// Whether loading the link failed
    /// </summary>
    private bool _hasLoadFailed;

    /// <summary>
    /// Whether a request is in progress
    /// </summary>
    private bool _isBusy;

    /// <summary>
    /// Whether the request in progress synchronizes the reading progress
    /// </summary>
    private bool _isSyncing;

    /// <summary>
    /// Whether the user is asked to confirm that the link is removed
    /// </summary>
    private bool _isConfirming;

    /// <summary>
    /// Resource key of the message about the last action, or <see langword="null"/> if there is none
    /// </summary>
    private string? _message;

    /// <summary>
    /// Number of seconds the user has to wait, which is only part of some messages
    /// </summary>
    private int _waitingSeconds;

    /// <summary>
    /// Number of times AniList was opened
    /// </summary>
    /// <remarks>
    /// The browser keeps the page alive until AniList answers. As part of the controls, the number locks the buttons in the meantime:
    /// another link would replace the cookie that belongs to the page being opened.
    /// </remarks>
    private int _startedLinks;

    /// <summary>
    /// Whether the user has left the page
    /// </summary>
    private bool _isClosed;

    #endregion // Fields

    #region Properties

    /// <summary>
    /// Manages the link
    /// </summary>
    [Inject]
    public required AniListLinkClient LinkClient { get; set; }

    /// <summary>
    /// Synchronizes the reading progress
    /// </summary>
    [Inject]
    public required ReadingProgressClient ProgressClient { get; set; }

    /// <summary>
    /// Knows whether the device is online
    /// </summary>
    [Inject]
    public required ConnectivityService Connectivity { get; set; }

    /// <summary>
    /// Reports a change of the time zone, in which the expiry date is shown
    /// </summary>
    [Inject]
    public required CollectionStore Store { get; set; }

    /// <summary>
    /// Provides the date of the expiry
    /// </summary>
    [Inject]
    public required CollectionCalendar Calendar { get; set; }

    /// <summary>
    /// Provides the current time and measures the lock
    /// </summary>
    [Inject]
    public required TimeProvider TimeProvider { get; set; }

    /// <summary>
    /// Provides the outcome and opens AniList
    /// </summary>
    [Inject]
    public required NavigationManager Navigation { get; set; }

    /// <summary>
    /// Whether the section can be operated
    /// </summary>
    private bool CanInteract => _isBusy == false && Connectivity.IsOnline;

    /// <summary>
    /// Whether the link is being loaded and there is nothing to show yet
    /// </summary>
    private bool IsLoading => _isBusy && _link == null;

    /// <summary>
    /// Whether the buttons that send a request are locked, because the controls have just been replaced
    /// </summary>
    private bool IsLocked => _controlLock.IsLocked(GetControls());

    /// <summary>
    /// Whether an account is linked and the link has not expired
    /// </summary>
    private bool HasUsableLink => _link?.Account is { } account && IsExpired(account) == false;

    /// <summary>
    /// Resource key of the message to show, or <see langword="null"/> if there is none
    /// </summary>
    private string? VisibleMessage => _message == LinkedMessage && _link?.Account == null
                                          ? null
                                          : _message;

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Checks whether a message reports a success
    /// </summary>
    /// <param name="message">Resource key of the message</param>
    /// <returns><see langword="true"/> for a success; <see langword="false"/> for a failure</returns>
    private static bool IsSuccess(string message)
    {
        return message is LinkedMessage or SynchronizedMessage;
    }

    /// <summary>
    /// Gets the state of the section that decides which controls are shown
    /// </summary>
    /// <returns>The state, which can be compared with another one</returns>
    private object GetControls()
    {
        return (_link != null, _hasLoadFailed, _link?.IsConfigured, _link?.Account != null, _isConfirming, _message, _startedLinks, HasUsableLink);
    }

    /// <summary>
    /// Checks whether the link to an account has expired
    /// </summary>
    /// <param name="account">Linked account</param>
    /// <returns><see langword="true"/> if the account has to be linked again</returns>
    private bool IsExpired(AniListLinkedAccountResponse account)
    {
        return account.ExpiresAt <= TimeProvider.GetUtcNow();
    }

    /// <summary>
    /// Formats the date on which the link to an account expires
    /// </summary>
    /// <param name="account">Linked account</param>
    /// <returns>The date in the time zone of the collection</returns>
    private string FormatExpiry(AniListLinkedAccountResponse account)
    {
        return ValueText.FormatDate(Calendar.GetDate(account.ExpiresAt));
    }

    /// <summary>
    /// Takes the outcome from the address after the user has returned from AniList
    /// </summary>
    /// <remarks>
    /// The query string is removed, so that loading the page again does not repeat the message.
    /// </remarks>
    private void TakeOutcome()
    {
        var parameters = new Uri(Navigation.Uri).Query
                                                .TrimStart('?')
                                                .Split('&')
                                                .Select(parameter => parameter.Split('=', 2))
                                                .Where(parameter => parameter[0] == AniListLinkQuery.OutcomeParameter)
                                                .ToList();

        if (parameters.Count == 0)
        {
            return;
        }

        var name = parameters[0].ElementAtOrDefault(1);

        // Enum.Parse would also accept numbers.
        if (Enum.GetNames<AniListLinkOutcome>().Contains(name))
        {
            _message = OutcomePrefix + name;
        }

        Navigation.NavigateTo("settings", replace: true);
    }

    /// <summary>
    /// Loads the link unless the device is offline
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task LoadAsync()
    {
        if (CanInteract == false)
        {
            return;
        }

        _isBusy = true;
        _hasLoadFailed = false;

        try
        {
            _link = await LinkClient.GetAsync();
            _hasLoadFailed = _link == null;
        }
        finally
        {
            _isBusy = false;
        }
    }

    /// <summary>
    /// Starts a link and opens AniList
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task LinkAsync()
    {
        // A second tap can arrive before the buttons are rendered as disabled.
        if (CanInteract == false || IsLocked)
        {
            return;
        }

        _isBusy = true;
        _message = null;

        string? url;

        try
        {
            url = await LinkClient.StartAsync();
        }
        finally
        {
            // A browser can restore the page with the back button, so it must stay usable after AniList was opened.
            _isBusy = false;
        }

        if (_isClosed)
        {
            return;
        }

        if (url == null)
        {
            _message = FailedMessage;

            return;
        }

        _startedLinks++;

        Navigation.NavigateTo(url, forceLoad: true);
    }

    /// <summary>
    /// Synchronizes the reading progress and reports the result
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    /// <remarks>
    /// If the link can no longer be used, the section loads it again: it may have been removed, replaced or marked as expired.
    /// </remarks>
    private async Task SyncAsync()
    {
        // A second tap can arrive before the buttons are rendered as disabled.
        if (CanInteract == false || IsLocked)
        {
            return;
        }

        _isBusy = true;
        _isSyncing = true;
        _message = null;

        ProgressSyncResult result;

        try
        {
            result = await ProgressClient.SyncAsync();
        }
        finally
        {
            _isBusy = false;
            _isSyncing = false;
        }

        if (_isClosed)
        {
            return;
        }

        _waitingSeconds = (int)Math.Ceiling(result.RetryAfter?.TotalSeconds ?? 0);
        _message = SyncPrefix + result.Status;

        if (result.Status == ProgressSyncStatus.NotLinked)
        {
            _link = null;

            await LoadAsync();
        }
    }

    /// <summary>
    /// Asks the user to confirm that the link is removed
    /// </summary>
    private void AskToUnlink()
    {
        if (CanInteract)
        {
            _isConfirming = true;
            _message = null;
        }
    }

    /// <summary>
    /// Keeps the link
    /// </summary>
    private void CancelUnlink()
    {
        if (CanInteract)
        {
            _isConfirming = false;
            _message = null;
        }
    }

    /// <summary>
    /// Removes the link after the user has confirmed it
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    /// <remarks>
    /// After a failure the confirmation stays open, so the user can try again or cancel.
    /// </remarks>
    private async Task UnlinkAsync()
    {
        // A second tap can arrive before the buttons are rendered as disabled.
        if (CanInteract == false || IsLocked || _isConfirming == false || _link == null)
        {
            return;
        }

        _isBusy = true;
        _message = null;

        try
        {
            if (await LinkClient.UnlinkAsync())
            {
                _link = new AniListLinkResponse
                        {
                            IsConfigured = _link.IsConfigured
                        };
                _isConfirming = false;
            }
            else
            {
                _message = UnlinkFailedMessage;
            }
        }
        finally
        {
            _isBusy = false;
        }
    }

    /// <summary>
    /// Renders the section after the connection was lost or has returned, and loads the link if this has not been possible yet
    /// </summary>
    private void OnConnectivityChanged()
    {
        InvokeAsync(async () =>
                    {
                        StateHasChanged();

                        if (_link == null)
                        {
                            var loading = LoadAsync();

                            StateHasChanged();

                            await loading;

                            StateHasChanged();
                        }
                    });
    }

    /// <summary>
    /// Renders the section after the collection has changed, which can contain another time zone
    /// </summary>
    private void OnStoreChanged()
    {
        InvokeAsync(StateHasChanged);
    }

    #endregion // Methods

    #region ComponentBase

    /// <inheritdoc/>
    protected override Task OnInitializedAsync()
    {
        Connectivity.Changed += OnConnectivityChanged;
        Store.Changed += OnStoreChanged;

        TakeOutcome();

        return LoadAsync();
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

    #region IDisposable

    /// <inheritdoc/>
    public void Dispose()
    {
        Connectivity.Changed -= OnConnectivityChanged;
        Store.Changed -= OnStoreChanged;

        _isClosed = true;

        _controlLock.Dispose();

        GC.SuppressFinalize(this);
    }

    #endregion // IDisposable
}