using System.Net;

using AngleSharp.Dom;

using Bunit;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

using Tsundoku.Client.Features.Settings;
using Tsundoku.Client.Features.Sync;
using Tsundoku.Client.Infrastructure.Connectivity;
using Tsundoku.Client.Tests.Features.Sync;
using Tsundoku.Client.Tests.Infrastructure;
using Tsundoku.Shared.Features.AniList;

namespace Tsundoku.Client.Tests.Features.Settings;

/// <summary>
/// Tests the section of the settings page that links an AniList account
/// </summary>
public sealed class AniListLinkSectionTests : ClientTestContext
{
    #region Constants

    /// <summary>
    /// Path of the link
    /// </summary>
    private const string LinkPath = "/api/anilist/link";

    /// <summary>
    /// Address at AniList returned by the server
    /// </summary>
    private const string AuthorizationUrl = "https://anilist.co/api/v2/oauth/authorize?state=1";

    /// <summary>
    /// Text of the button that links an account
    /// </summary>
    private const string LinkText = "Link AniList account";

    /// <summary>
    /// Text of the button that replaces the linked account
    /// </summary>
    private const string LinkAgainText = "Link again";

    /// <summary>
    /// Text of the buttons that remove the link
    /// </summary>
    private const string UnlinkText = "Unlink";

    /// <summary>
    /// Text of the button that keeps the link
    /// </summary>
    private const string CancelText = "Cancel";

    /// <summary>
    /// Message after a failed link
    /// </summary>
    private const string LinkFailedText = "AniList could not be linked. Please try again.";

    /// <summary>
    /// Message after a failed removal
    /// </summary>
    private const string UnlinkFailedText = "The link could not be removed. Please try again.";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Clock of the section
    /// </summary>
    private readonly FakeTimeProvider _timeProvider = new(new DateTimeOffset(2026, 12, 31, 12, 0, 0, TimeSpan.Zero));

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="AniListLinkSectionTests"/> class
    /// </summary>
    public AniListLinkSectionTests()
    {
        _timeProvider.SetLocalTimeZone(TimeZoneInfo.Utc);

        Services.AddSingleton<TimeProvider>(_timeProvider);

        Server.Respond(HttpMethod.Delete, LinkPath, HttpStatusCode.NoContent);
        Server.Respond(HttpMethod.Post,
                       LinkPath,
                       HttpStatusCode.OK,
                       new AniListLinkStartResponse
                       {
                           AuthorizationUrl = AuthorizationUrl
                       });
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// Without a linked account the section explains the link and offers it
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task UnlinkedStateOffersLink()
    {
        var cut = await RenderSectionAsync(CreateLink(null));

        Assert.Contains("read your reading progress", cut.Markup, StringComparison.Ordinal);
        Assert.Equal([LinkText], GetButtons(cut));
        Assert.Empty(cut.FindAll("img, a"));
    }

    /// <summary>
    /// Without an API client the section refers to the system settings instead of offering the link
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task MissingApiClientIsExplained()
    {
        var cut = await RenderSectionAsync(CreateLink(null, false));

        Assert.Contains("needs an AniList API client", cut.Markup, StringComparison.Ordinal);
        Assert.Equal("settings/system", cut.Find("a").GetAttribute("href"));
        Assert.Empty(GetButtons(cut));
    }

    /// <summary>
    /// A linked account is shown with its name, avatar and expiry date
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task LinkedAccountIsShown()
    {
        var account = CreateAccount(avatarImageId: Guid.CreateVersion7());
        var cut = await RenderSectionAsync(CreateLink(account));

        Assert.Equal("Alice", cut.Find(".anilist-account__name").TextContent);
        Assert.Equal($"api/covers/{account.AvatarImageId}", cut.Find("img").GetAttribute("src"));
        Assert.Equal("Valid until 12/31/2027", cut.Find(".anilist-account__detail").TextContent);
        Assert.Equal([UnlinkText, LinkAgainText], GetButtons(cut));
        Assert.Empty(cut.FindAll("[role=alert], [role=status], a"));
    }

    /// <summary>
    /// An account without an avatar is shown without an image
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task AccountWithoutAvatarHasNoImage()
    {
        var cut = await RenderSectionAsync(CreateLink(CreateAccount()));

        Assert.Equal("Alice", cut.Find(".anilist-account__name").TextContent);
        Assert.Empty(cut.FindAll("img"));
    }

    /// <summary>
    /// The time of the expiry decides whether the link has expired, not its date
    /// </summary>
    /// <param name="seconds">Seconds until the expiry</param>
    /// <param name="isExpired">Whether the link is expected to be expired</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(60, false)]
    [InlineData(0, true)]
    [InlineData(-60, true)]
    public async Task ExpiredLinkIsReported(int seconds, bool isExpired)
    {
        var cut = await RenderSectionAsync(CreateLink(CreateAccount(_timeProvider.GetUtcNow().AddSeconds(seconds))));

        Assert.Equal(isExpired, cut.Markup.Contains("The link expired on 12/31/2026. Link your account again.", StringComparison.Ordinal));
        Assert.Equal(isExpired == false, cut.Markup.Contains("Valid until 12/31/2026", StringComparison.Ordinal));
        Assert.Equal([UnlinkText, LinkAgainText], GetButtons(cut));
    }

    /// <summary>
    /// If the API client was removed, a linked account can still be unlinked
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task LinkedAccountWithoutApiClientCanOnlyBeUnlinked()
    {
        var cut = await RenderSectionAsync(CreateLink(CreateAccount(), false));

        Assert.Equal("Alice", cut.Find(".anilist-account__name").TextContent);
        Assert.Contains("needs an AniList API client", cut.Markup, StringComparison.Ordinal);
        Assert.Equal([UnlinkText], GetButtons(cut));

        await UnlinkAsync(cut);

        Assert.Empty(GetButtons(cut));
    }

    /// <summary>
    /// While the link is loading, an indicator is shown; a failure can be repeated
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task FailedLoadCanBeRepeated()
    {
        var response = new TaskCompletionSource<HttpResponseMessage>(TaskCreationOptions.RunContinuationsAsynchronously);

        Server.RespondAsync(HttpMethod.Get, LinkPath, _ => response.Task);

        var cut = Render<AniListLinkSection>();

        Assert.NotEmpty(cut.FindAll(".loading-indicator"));
        Assert.Empty(GetButtons(cut));

        response.SetResult(new HttpResponseMessage(HttpStatusCode.InternalServerError));

        cut.WaitForAssertion(() => Assert.Contains("could not be loaded", cut.Find("[role=alert]").TextContent, StringComparison.Ordinal));
        Assert.Empty(cut.FindAll(".loading-indicator"));

        RespondLink(CreateLink(null));

        await FindButton(cut, "Try again").ClickAsync();

        cut.WaitForAssertion(() => Assert.Equal([LinkText], GetButtons(cut)));
        Assert.Empty(cut.FindAll("[role=alert]"));
    }

    /// <summary>
    /// While offline nothing is loaded, and the section catches up when the connection returns
    /// </summary>
    [Fact]
    public void LinkIsLoadedAfterReconnecting()
    {
        var connectivity = Services.GetRequiredService<ConnectivityService>();

        RespondLink(CreateLink(null));
        connectivity.OnConnectivityChanged(false);

        var cut = Render<AniListLinkSection>();

        Assert.Contains("You are offline", cut.Find("[role=status]").TextContent, StringComparison.Ordinal);
        Assert.Empty(Server.Requests);

        connectivity.OnConnectivityChanged(true);

        cut.WaitForAssertion(() => Assert.Equal([LinkText], GetButtons(cut)));
        Assert.DoesNotContain("You are offline", cut.Markup, StringComparison.Ordinal);
    }

    /// <summary>
    /// While offline the controls are disabled and send nothing
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task ControlsAreDisabledWhileOffline()
    {
        var connectivity = Services.GetRequiredService<ConnectivityService>();
        var cut = await RenderSectionAsync(CreateLink(CreateAccount()));

        connectivity.OnConnectivityChanged(false);

        cut.WaitForAssertion(() => Assert.True(cut.Find("fieldset").HasAttribute("disabled")));

        await FindButton(cut, LinkAgainText).ClickAsync();
        await FindButton(cut, UnlinkText).ClickAsync();

        Assert.Equal([UnlinkText, LinkAgainText], GetButtons(cut));
        Assert.Equal(0, CountRequests(HttpMethod.Post));

        connectivity.OnConnectivityChanged(true);

        cut.WaitForAssertion(() => Assert.False(cut.Find("fieldset").HasAttribute("disabled")));
        Assert.Equal(1, CountRequests(HttpMethod.Get));
    }

    /// <summary>
    /// The link button opens AniList, and the page stays usable in case the user returns with the back button
    /// </summary>
    /// <param name="isLinked">Whether an account is already linked</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task LinkOpensAniList(bool isLinked)
    {
        var cut = await RenderSectionAsync(CreateLink(isLinked ? CreateAccount() : null));

        await FindButton(cut, isLinked ? LinkAgainText : LinkText).ClickAsync();

        var navigation = Assert.Single(Navigation.History);

        Assert.Equal(AuthorizationUrl, navigation.Uri);
        Assert.True(navigation.Options.ForceLoad);

        await WaitForUnlockAsync(cut);
    }

    /// <summary>
    /// A second tap while the browser opens AniList starts no other link, but later the user can start again
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task DoubleTapOnLinkStartsOnce()
    {
        var cut = await RenderSectionAsync(CreateLink(null));

        await FindButton(cut, LinkText).ClickAsync();

        Assert.True(FindButton(cut, LinkText).HasAttribute("disabled"));

        await FindButton(cut, LinkText).ClickAsync();

        Assert.Equal(1, CountRequests(HttpMethod.Post));
        Assert.Single(Navigation.History);

        await WaitForUnlockAsync(cut);
        await FindButton(cut, LinkText).ClickAsync();

        Assert.Equal(2, CountRequests(HttpMethod.Post));
    }

    /// <summary>
    /// A user who leaves the page before the server has answered is not sent to AniList anymore
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task LeavingPageKeepsAniListClosed()
    {
        var response = new TaskCompletionSource<HttpResponseMessage>();
        var cut = await RenderSectionAsync(CreateLink(null));

        Server.RespondAsync(HttpMethod.Post, LinkPath, _ => response.Task);

        var click = FindButton(cut, LinkText).ClickAsync();

        await DisposeComponentsAsync();

        response.SetResult(new HttpResponseMessage(HttpStatusCode.OK)
                           {
                               Content = new StringContent($$"""{ "authorizationUrl": "{{AuthorizationUrl}}" }""", null, "application/json")
                           });

        await click;

        Assert.Empty(Navigation.History);
    }

    /// <summary>
    /// A link that cannot be started is reported
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task FailedStartIsReported()
    {
        Server.Respond(HttpMethod.Post, LinkPath, HttpStatusCode.Conflict);

        var cut = await RenderSectionAsync(CreateLink(null));

        await FindButton(cut, LinkText).ClickAsync();

        Assert.Equal(LinkFailedText, cut.Find("[role=alert]").TextContent);
        Assert.Empty(Navigation.History);

        await WaitForUnlockAsync(cut);
    }

    /// <summary>
    /// The link is only removed after a confirmation that names the account
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task UnlinkAsksForConfirmation()
    {
        var cut = await RenderSectionAsync(CreateLink(CreateAccount()));

        await FindButton(cut, UnlinkText).ClickAsync();

        Assert.Contains("Unlink the AniList account \"Alice\"? This also removes your reading progress from Tsundoku.", cut.Find("fieldset").TextContent, StringComparison.Ordinal);
        Assert.Equal([CancelText, UnlinkText], GetButtons(cut));

        await FindButton(cut, CancelText).ClickAsync();

        Assert.Equal([UnlinkText, LinkAgainText], GetButtons(cut));
        Assert.Equal(0, CountRequests(HttpMethod.Delete));

        await UnlinkAsync(cut);

        Assert.Equal(1, CountRequests(HttpMethod.Delete));
        Assert.Equal([LinkText], GetButtons(cut));
        Assert.DoesNotContain("Alice", cut.Markup, StringComparison.Ordinal);
    }

    /// <summary>
    /// The second tap of a double tap on the button that asks for the confirmation does not confirm it
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task DoubleTapDoesNotUnlink()
    {
        var cut = await RenderSectionAsync(CreateLink(CreateAccount()));

        await FindButton(cut, UnlinkText).ClickAsync();

        Assert.True(FindButton(cut, UnlinkText).HasAttribute("disabled"));
        Assert.False(FindButton(cut, CancelText).HasAttribute("disabled"));

        await FindButton(cut, UnlinkText).ClickAsync();

        Assert.Equal(0, CountRequests(HttpMethod.Delete));

        await WaitForUnlockAsync(cut);
        await FindButton(cut, UnlinkText).ClickAsync();

        Assert.Equal(1, CountRequests(HttpMethod.Delete));
    }

    /// <summary>
    /// The second tap of a double tap on the button that keeps the link does not open AniList
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task DoubleTapOnCancelDoesNotOpenAniList()
    {
        var cut = await RenderSectionAsync(CreateLink(CreateAccount()));

        await FindButton(cut, UnlinkText).ClickAsync();
        await WaitForUnlockAsync(cut);
        await FindButton(cut, CancelText).ClickAsync();

        await AssertIsLockedAsync(cut, LinkAgainText);
    }

    /// <summary>
    /// The second tap of a double tap on the confirmation does not open AniList
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task DoubleTapOnConfirmationDoesNotOpenAniList()
    {
        var cut = await RenderSectionAsync(CreateLink(CreateAccount()));

        await UnlinkAsync(cut);

        await AssertIsLockedAsync(cut, LinkText);
    }

    /// <summary>
    /// After a failed removal the confirmation stays open, so the user can try again
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task FailedUnlinkIsReported()
    {
        Server.Respond(HttpMethod.Delete, LinkPath, HttpStatusCode.InternalServerError);

        var cut = await RenderSectionAsync(CreateLink(CreateAccount()));

        await UnlinkAsync(cut);

        Assert.Equal(UnlinkFailedText, cut.Find("[role=alert]").TextContent);
        Assert.Equal([CancelText, UnlinkText], GetButtons(cut));

        Server.Respond(HttpMethod.Delete, LinkPath, HttpStatusCode.NoContent);

        await WaitForUnlockAsync(cut);
        await FindButton(cut, UnlinkText).ClickAsync();

        Assert.Empty(cut.FindAll("[role=alert]"));
        Assert.Equal([LinkText], GetButtons(cut));
    }

    /// <summary>
    /// Giving up after a failed removal takes the message away as well
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task CancelRemovesFailureOfUnlink()
    {
        Server.Respond(HttpMethod.Delete, LinkPath, HttpStatusCode.InternalServerError);

        var cut = await RenderSectionAsync(CreateLink(CreateAccount()));

        await UnlinkAsync(cut);
        await FindButton(cut, CancelText).ClickAsync();

        Assert.Empty(cut.FindAll("[role=alert]"));
        Assert.Equal([UnlinkText, LinkAgainText], GetButtons(cut));
    }

    /// <summary>
    /// The outcome of the return from AniList is shown and removed from the address, so that a reload does not repeat it
    /// </summary>
    /// <param name="query">Query string of the page</param>
    /// <param name="isLinked">Whether an account is linked</param>
    /// <param name="expected">Expected message, or <see langword="null"/> if none is expected</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData("?aniList=Linked", true, "Your AniList account is linked.")]
    [InlineData("?aniList=Linked", false, null)]
    [InlineData("?aniList=Denied", false, "AniList was not linked because access was denied.")]
    [InlineData("?aniList=InvalidState", false, "The request to link AniList is invalid or has expired. Please start again.")]
    [InlineData("?aniList=Failed", true, LinkFailedText)]
    [InlineData("?other=1&aniList=Failed", false, LinkFailedText)]
    [InlineData("?aniList=Unknown", true, null)]
    [InlineData("?aniList=0", true, null)]
    [InlineData("?aniList", true, null)]
    public async Task OutcomeIsShownOnce(string query, bool isLinked, string? expected)
    {
        Navigation.NavigateTo($"settings{query}");

        var cut = await RenderSectionAsync(CreateLink(isLinked ? CreateAccount() : null));

        Assert.Equal(expected == null ? [] : [expected], cut.FindAll("[role=alert], [role=status]").Select(message => message.TextContent));
        Assert.Equal("http://localhost/settings", Navigation.Uri);
        Assert.True(Navigation.History.First().Options.ReplaceHistoryEntry);
    }

    /// <summary>
    /// The address stays as it is if the user did not return from AniList
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task OtherAddressIsKept()
    {
        await RenderSectionAsync(CreateLink(null));

        Assert.Empty(Navigation.History);
    }

    /// <summary>
    /// The outcome disappears with the next action and does not come back
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task NextActionRemovesOutcome()
    {
        Navigation.NavigateTo("settings?aniList=Failed");

        var cut = await RenderSectionAsync(CreateLink(CreateAccount()));

        Assert.NotEmpty(cut.FindAll("[role=alert]"));

        await FindButton(cut, UnlinkText).ClickAsync();

        Assert.Empty(cut.FindAll("[role=alert]"));

        await WaitForUnlockAsync(cut);
        await FindButton(cut, UnlinkText).ClickAsync();

        Assert.Equal([LinkText], GetButtons(cut));
        Assert.Empty(cut.FindAll("[role=alert], [role=status]"));
    }

    /// <summary>
    /// The outcome stays while the connection is lost and after a repeated load
    /// </summary>
    [Fact]
    public void LoadingKeepsOutcome()
    {
        var connectivity = Services.GetRequiredService<ConnectivityService>();

        Navigation.NavigateTo("settings?aniList=Linked");
        RespondLink(CreateLink(CreateAccount()));
        connectivity.OnConnectivityChanged(false);

        var cut = Render<AniListLinkSection>();

        Assert.DoesNotContain("Your AniList account is linked.", cut.Markup, StringComparison.Ordinal);

        connectivity.OnConnectivityChanged(true);

        cut.WaitForAssertion(() => Assert.Contains("Your AniList account is linked.", cut.Markup, StringComparison.Ordinal));
    }

    /// <summary>
    /// The section can be shown before the collection is loaded, so the date is updated once the time zone is known
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task ExpiryFollowsTimeZoneOfCollection()
    {
        var cut = await RenderSectionAsync(CreateLink(CreateAccount(new DateTimeOffset(2027, 12, 30, 23, 30, 0, TimeSpan.Zero))));

        Assert.Contains("Valid until 12/30/2027", cut.Markup, StringComparison.Ordinal);

        Services.GetRequiredService<CollectionStore>()
                .ApplyChanges(SyncTestData.CreateChangesInTimeZone("Europe/Berlin", 1), []);

        cut.WaitForAssertion(() => Assert.Contains("Valid until 12/31/2027", cut.Markup, StringComparison.Ordinal));
    }

    /// <summary>
    /// Creates a link returned by the server
    /// </summary>
    /// <param name="account">Linked account, or <see langword="null"/> if none is linked</param>
    /// <param name="isConfigured">Whether an API client is configured</param>
    /// <returns>The link</returns>
    private static AniListLinkResponse CreateLink(AniListLinkedAccountResponse? account, bool isConfigured = true)
    {
        return new AniListLinkResponse
               {
                   IsConfigured = isConfigured,
                   Account = account
               };
    }

    /// <summary>
    /// Creates a linked account
    /// </summary>
    /// <param name="expiresAt">Time of the expiry; by default in one year</param>
    /// <param name="avatarImageId">Identifier of the avatar</param>
    /// <returns>The account</returns>
    private static AniListLinkedAccountResponse CreateAccount(DateTimeOffset? expiresAt = null, Guid? avatarImageId = null)
    {
        return new AniListLinkedAccountResponse
               {
                   UserName = "Alice",
                   AvatarImageId = avatarImageId,
                   ExpiresAt = expiresAt ?? new DateTimeOffset(2027, 12, 31, 12, 0, 0, TimeSpan.Zero)
               };
    }

    /// <summary>
    /// Gets the texts of the buttons in their order
    /// </summary>
    /// <param name="cut">Rendered section</param>
    /// <returns>The texts</returns>
    private static IEnumerable<string> GetButtons(IRenderedComponent<AniListLinkSection> cut)
    {
        return cut.FindAll("button").Select(button => button.TextContent);
    }

    /// <summary>
    /// Finds a button
    /// </summary>
    /// <param name="cut">Rendered section</param>
    /// <param name="text">Text of the button</param>
    /// <returns>The button</returns>
    private static IElement FindButton(IRenderedComponent<AniListLinkSection> cut, string text)
    {
        return cut.FindAll("button").Single(button => button.TextContent == text);
    }

    /// <summary>
    /// Sets the link the server returns
    /// </summary>
    /// <param name="link">Link</param>
    private void RespondLink(AniListLinkResponse link)
    {
        Server.Respond(HttpMethod.Get, LinkPath, HttpStatusCode.OK, link);
    }

    /// <summary>
    /// Counts the requests sent to the server
    /// </summary>
    /// <param name="method">HTTP method</param>
    /// <returns>The number of requests</returns>
    private int CountRequests(HttpMethod method)
    {
        return Server.Requests.Count(request => request.Method == method && request.Path == LinkPath);
    }

    /// <summary>
    /// Renders the section with a link and waits until its buttons are unlocked
    /// </summary>
    /// <param name="link">Link returned by the server</param>
    /// <returns>The rendered section</returns>
    private async Task<IRenderedComponent<AniListLinkSection>> RenderSectionAsync(AniListLinkResponse link)
    {
        RespondLink(link);

        var cut = Render<AniListLinkSection>();

        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll(".loading-indicator")));

        await WaitForUnlockAsync(cut);

        return cut;
    }

    /// <summary>
    /// Waits until the buttons are unlocked after the controls have been replaced
    /// </summary>
    /// <param name="cut">Rendered section</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task WaitForUnlockAsync(IRenderedComponent<AniListLinkSection> cut)
    {
        await cut.InvokeAsync(() => _timeProvider.Advance(TimeSpan.FromSeconds(1)));

        cut.WaitForAssertion(() => Assert.DoesNotContain(cut.FindAll("button, fieldset"), control => control.HasAttribute("disabled")));
    }

    /// <summary>
    /// Asks for the confirmation and confirms it
    /// </summary>
    /// <param name="cut">Rendered section with a linked account</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task UnlinkAsync(IRenderedComponent<AniListLinkSection> cut)
    {
        await FindButton(cut, UnlinkText).ClickAsync();
        await WaitForUnlockAsync(cut);
        await FindButton(cut, UnlinkText).ClickAsync();
    }

    /// <summary>
    /// Asserts that a button that has just appeared starts no link before the lock has ended
    /// </summary>
    /// <param name="cut">Rendered section</param>
    /// <param name="text">Text of the button</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task AssertIsLockedAsync(IRenderedComponent<AniListLinkSection> cut, string text)
    {
        Assert.True(FindButton(cut, text).HasAttribute("disabled"));

        await FindButton(cut, text).ClickAsync();

        Assert.Equal(0, CountRequests(HttpMethod.Post));
        Assert.Empty(Navigation.History);

        await WaitForUnlockAsync(cut);
        await FindButton(cut, text).ClickAsync();

        Assert.Equal(1, CountRequests(HttpMethod.Post));
    }

    #endregion // Methods
}