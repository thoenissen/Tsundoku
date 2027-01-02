using System.Net;

using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

using Tsundoku.Client.Features.Sync;
using Tsundoku.Client.Infrastructure.Localization;
using Tsundoku.Client.Layout;
using Tsundoku.Client.Tests.Features.Sync;
using Tsundoku.Client.Tests.Infrastructure;
using Tsundoku.Shared.Features.Account;
using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Client.Tests.Layout;

/// <summary>
/// Tests the layout of the application
/// </summary>
public sealed class MainLayoutTests : ClientTestContext
{
    #region Constants

    /// <summary>
    /// Path of the change feed
    /// </summary>
    private const string ChangesPath = "/api/sync/changes";

    #endregion // Constants

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="MainLayoutTests"/> class
    /// </summary>
    public MainLayoutTests()
    {
        AddAuthorization().SetAuthorized("Alice");
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// The navigation links to all main areas of the application
    /// </summary>
    [Fact]
    public void NavigationLinksToMainAreas()
    {
        StubUser("en");

        var cut = RenderLayout();
        var links = cut.FindAll(".app-nav a").Select(link => link.GetAttribute("href")).ToList();

        Assert.Equal([string.Empty, "series", "scan", "orders", "suggestions", "settings"], links);
        Assert.Equal("Main navigation", cut.Find(".app-nav").GetAttribute("aria-label"));
    }

    /// <summary>
    /// The app bar shows the signed-in user and a sign-out form posting to the server
    /// </summary>
    [Fact]
    public void AppBarShowsUserAndSignOut()
    {
        StubUser("en");

        var cut = RenderLayout();

        Assert.Equal("Alice", cut.Find(".app-bar__user").TextContent);
        Assert.Equal("account/logout", cut.Find(".app-bar__sign-out").GetAttribute("action"));
        Assert.Equal("post", cut.Find(".app-bar__sign-out").GetAttribute("method"));
        Assert.Contains("Page content", cut.Markup, StringComparison.Ordinal);
    }

    /// <summary>
    /// When the culture of the user differs from the current culture, it is stored and the application is reloaded
    /// </summary>
    [Fact]
    public void DifferentUserCultureReloadsApplication()
    {
        StubUser("de");

        var cut = RenderLayout();

        cut.WaitForAssertion(() => Assert.True(Navigation.History.FirstOrDefault()?.Options.ForceLoad));

        var invocation = JSInterop.VerifyInvoke("localStorage.setItem");

        Assert.Equal([CultureService.StorageKey, "de"], invocation.Arguments);
    }

    /// <summary>
    /// When the culture of the user is already applied, the application is not reloaded
    /// </summary>
    [Fact]
    public void MatchingUserCultureKeepsApplication()
    {
        StubUser("en");

        RenderLayout();

        Assert.Empty(Navigation.History);
        JSInterop.VerifyNotInvoke("localStorage.setItem");
    }

    /// <summary>
    /// The layout loads the collection of a signed-in user once
    /// </summary>
    [Fact]
    public void CollectionIsLoadedOnce()
    {
        var series = SyncTestData.CreateSeries();

        StubUser("en");
        Server.Respond(HttpMethod.Get, ChangesPath, HttpStatusCode.OK, SyncTestData.CreateChanges(1, series));

        var cut = RenderLayout();
        var store = Services.GetRequiredService<CollectionStore>();

        cut.WaitForAssertion(() => Assert.Equal([series], store.GetSeries()));

        Assert.Single(Server.Requests, request => request.Path == ChangesPath);
    }

    /// <summary>
    /// Without a signed-in user the collection is not requested
    /// </summary>
    [Fact]
    public void CollectionIsNotLoadedWithoutUser()
    {
        Server.Respond(HttpMethod.Get, "/api/account/me", HttpStatusCode.Unauthorized);

        RenderLayout();

        Assert.DoesNotContain(Server.Requests, request => request.Path == ChangesPath);
    }

    /// <summary>
    /// The layout is rendered even if the collection cannot be loaded, and the pages can tell that the load failed
    /// </summary>
    [Fact]
    public void FailedLoadKeepsLayout()
    {
        StubUser("en");
        Server.Fail(HttpMethod.Get, ChangesPath);

        var cut = RenderLayout();

        var store = Services.GetRequiredService<CollectionStore>();

        cut.WaitForAssertion(() => Assert.True(store.HasLoadFailed));

        Assert.Contains(Server.Requests, request => request.Path == ChangesPath);
        Assert.Contains("Page content", cut.Markup, StringComparison.Ordinal);
        Assert.False(store.IsLoaded);
    }

    /// <summary>
    /// Without a connection the collection stored on the device is loaded for the stored user
    /// </summary>
    [Fact]
    public void StoredCollectionIsLoadedWithoutServer()
    {
        var series = SyncTestData.CreateSeries();
        var module = JSInterop.SetupModule(LocalStore.ModulePath);

        module.Setup<CurrentUserResponse?>(LocalStore.LoadUserFunction).SetResult(CreateUser("en"));
        module.Setup<StoredCollection?>(LocalStore.LoadCollectionFunction)
              .SetResult(new StoredCollection
                         {
                             Changes = SyncTestData.CreateCompleteChanges(5, series),
                             Format = LocalStore.Format
                         });

        Server.Fail(HttpMethod.Get, "/api/account/me");
        Server.Fail(HttpMethod.Get, ChangesPath);

        var cut = RenderLayout();
        var store = Services.GetRequiredService<CollectionStore>();

        cut.WaitForAssertion(() => Assert.Contains(Server.Requests, request => request.Path == ChangesPath));

        Assert.Equal([series], store.GetSeries());
        Assert.True(store.IsLoaded);
        Assert.False(store.HasLoadFailed);
    }

    /// <summary>
    /// Changes the app has kept when it was closed are sent after the start, and the app bar shows their number until then
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task StoredChangesAreSentAfterStart()
    {
        var series = SyncTestData.CreateSeries();
        var edition = SyncTestData.CreateEdition(series);
        var volume = SyncTestData.CreateVolume(edition);
        var collection = new CollectionServerStub(Server);

        collection.Store(series, edition, volume);

        using (var closed = new ClientInstance(Server, TimeProvider.System, new DeviceStorage()))
        {
            await closed.SyncService.PullAsync();

            Server.Fail(HttpMethod.Post, CollectionServerStub.CommandsPath);

            await closed.Dispatcher.DispatchAsync([SyncTestData.CreateStatusCommand(volume, VolumeStatus.Ordered)]);

            using (var device = closed.Restart())
            {
                var answer = new TaskCompletionSource();

                StubUser("en");
                Server.RespondAsync(HttpMethod.Post,
                                    CollectionServerStub.CommandsPath,
                                    async _ =>
                                    {
                                        await answer.Task;

                                        return collection.CreateResponse(collection.SentCommands[^1], _ => null);
                                    });
                device.AddAuthorization().SetAuthorized("Alice");

                var cut = device.Render<MainLayout>();

                cut.WaitForAssertion(() => Assert.Equal("Changes waiting to be sent: 1", cut.Find(".app-bar .outbox-status").GetAttribute("title")));

                answer.SetResult();

                cut.WaitForAssertion(() => Assert.Empty(cut.FindAll(".outbox-status")));
                Assert.Equal(collection.SentCommands[0], collection.SentCommands[1]);
                Assert.Equal(VolumeStatus.Ordered, device.Store.FindVolume(volume.Id)?.Status);
            }
        }
    }

    /// <summary>
    /// Refused changes are reported on every page
    /// </summary>
    [Fact]
    public void RefusedChangesAreReported()
    {
        StubUser("en");

        var cut = RenderLayout();
        var command = SyncTestData.CreateCommandsOfEveryType()[0];

        Assert.Empty(cut.FindAll(".app-notice"));

        Services.GetRequiredService<CollectionStore>()
                .AddRefusals([
                                 new OutboxRefusal
                                 {
                                     CommandId = command.CommandId,
                                     Command = command,
                                     Reason = OutboxRefusalReason.NotSaved
                                 }
                             ]);

        cut.WaitForAssertion(() => Assert.Contains("Not everything was saved", cut.Find(".app-notices .app-notice").TextContent, StringComparison.Ordinal));
    }

    /// <summary>
    /// Creates a user
    /// </summary>
    /// <param name="culture">Culture of the user</param>
    /// <returns>The user</returns>
    private static CurrentUserResponse CreateUser(string culture)
    {
        return new CurrentUserResponse
               {
                   Id = Guid.CreateVersion7(),
                   DisplayName = "Alice",
                   Culture = culture
               };
    }

    /// <summary>
    /// Lets the server return the signed-in user
    /// </summary>
    /// <param name="culture">Culture of the user</param>
    private void StubUser(string culture)
    {
        Server.Respond(HttpMethod.Get,
                       "/api/account/me",
                       HttpStatusCode.OK,
                       CreateUser(culture));
    }

    /// <summary>
    /// Renders the layout around a page
    /// </summary>
    /// <returns>The rendered layout</returns>
    private IRenderedComponent<MainLayout> RenderLayout()
    {
        RenderFragment body = builder => builder.AddContent(0, "Page content");

        return Render<MainLayout>(parameters => parameters.Add(layout => layout.Body, body));
    }

    #endregion // Methods
}