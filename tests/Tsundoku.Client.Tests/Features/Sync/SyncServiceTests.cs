using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;

using Bunit;

using Microsoft.Extensions.DependencyInjection;

using Tsundoku.Client.Features.Sync;
using Tsundoku.Client.Tests.Infrastructure;
using Tsundoku.Shared.Features.Sync;

namespace Tsundoku.Client.Tests.Features.Sync;

/// <summary>
/// Tests how the collection is loaded from the device and from the server
/// </summary>
public sealed class SyncServiceTests : ClientTestContext
{
    #region Constants

    /// <summary>
    /// Path of the change feed
    /// </summary>
    private const string ChangesPath = "/api/sync/changes";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// JavaScript module of the local store
    /// </summary>
    private readonly BunitJSModuleInterop _module;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="SyncServiceTests"/> class
    /// </summary>
    public SyncServiceTests()
    {
        _module = JSInterop.SetupModule(LocalStore.ModulePath);
    }

    #endregion // Constructor

    #region Properties

    /// <summary>
    /// Service under test
    /// </summary>
    private SyncService Service => Services.GetRequiredService<SyncService>();

    /// <summary>
    /// Store read by the pages
    /// </summary>
    private CollectionStore Store => Services.GetRequiredService<CollectionStore>();

    #endregion // Properties

    #region Methods

    /// <summary>
    /// The stored collection is visible while the first request is not answered, which continues at the stored cursor, and is loaded only once
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task StoredCollectionIsShownBeforeFirstAnswer()
    {
        var stored = SyncTestData.CreateSeries();
        var added = SyncTestData.CreateSeries(2);
        var response = new TaskCompletionSource<HttpResponseMessage>(TaskCreationOptions.RunContinuationsAsynchronously);

        SetupStoredCollection(SyncTestData.CreateCompleteChanges(5, stored));
        Server.RespondAsync(HttpMethod.Get, ChangesPath, _ => response.Task);

        var pull = Service.PullAsync();

        Assert.Equal([stored], Store.GetSeries());
        Assert.True(Store.IsLoaded);
        Assert.Equal($"?since=5&database={SyncTestData.DatabaseId}", Assert.Single(Server.Requests).Query);

        response.SetResult(CreateResponse(SyncTestData.CreateChanges(6, added)));

        Assert.True(await pull);
        Assert.Equal([1, 2], Store.GetSeries().Select(series => series.AniListMediaId).Order());

        Server.Respond(HttpMethod.Get, ChangesPath, HttpStatusCode.OK, SyncTestData.CreateChanges(6));

        Assert.True(await Service.PullAsync());
        Assert.Equal($"?since=6&database={SyncTestData.DatabaseId}", Server.Requests[1].Query);

        _module.VerifyInvoke(LocalStore.LoadCollectionFunction, 1);
    }

    /// <summary>
    /// A failed pull keeps the stored collection, is not reported to the pages and saves nothing
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task FailedPullKeepsStoredCollection()
    {
        var stored = SyncTestData.CreateSeries();

        SetupStoredCollection(SyncTestData.CreateCompleteChanges(5, stored));
        Server.Fail(HttpMethod.Get, ChangesPath);

        Assert.False(await Service.PullAsync());

        Assert.Equal([stored], Store.GetSeries());
        Assert.False(Store.HasLoadFailed);

        _module.VerifyNotInvoke(LocalStore.SaveChangesFunction);
    }

    /// <summary>
    /// The changes of every pull are saved with the cursor of their request
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task ChangesAreSavedWithCursorOfRequest()
    {
        foreach (var cursor in new[] { 4, 7 })
        {
            Server.Respond(HttpMethod.Get, ChangesPath, HttpStatusCode.OK, SyncTestData.CreateChanges(cursor));

            await Service.PullAsync();
        }

        var saves = _module.VerifyInvoke(LocalStore.SaveChangesFunction, 2)
                           .Select(invocation => (Assert.IsType<SyncChangesResponse>(invocation.Arguments[0]).Cursor, invocation.Arguments[1]));

        Assert.Equal([(4L, 0L), (7L, 4L)], saves);
        Assert.Equal(["?since=0", $"?since=4&database={SyncTestData.DatabaseId}"], Server.Requests.Select(request => request.Query));
    }

    /// <summary>
    /// If the stored collection cannot be read, the whole collection is requested, shown and saved
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task UnreadableCollectionIsLoadedAgain()
    {
        var runtime = new JsonJSRuntime();
        var stored = JsonSerializer.SerializeToNode(new StoredCollection
                                                    {
                                                        Changes = SyncTestData.CreateCompleteChanges(5, SyncTestData.CreateSeries()),
                                                        Format = LocalStore.Format
                                                    },
                                                    JsonSerializerOptions.Web)!;
        var series = SyncTestData.CreateSeries(2);

        Assert.True(stored["changes"]!["series"]![0]!.AsObject().Remove("titleRomaji"));

        runtime.Results[LocalStore.LoadCollectionFunction] = stored.ToJsonString();
        Server.Respond(HttpMethod.Get, ChangesPath, HttpStatusCode.OK, SyncTestData.CreateCompleteChanges(6, series));

        var service = new SyncService(Services.GetRequiredService<SyncClient>(), Store, new LocalStore(runtime));

        Assert.True(await service.PullAsync());

        Assert.Equal("?since=0", Assert.Single(Server.Requests).Query);
        Assert.Equal([series], Store.GetSeries());
        Assert.Equal(["import", LocalStore.LoadCollectionFunction, LocalStore.SaveChangesFunction], runtime.Calls);
    }

    /// <summary>
    /// Creates the answer to a pull
    /// </summary>
    /// <param name="changes">Changes</param>
    /// <returns>The answer</returns>
    private static HttpResponseMessage CreateResponse(SyncChangesResponse changes)
    {
        return new HttpResponseMessage(HttpStatusCode.OK)
               {
                   Content = JsonContent.Create(changes)
               };
    }

    /// <summary>
    /// Stores a collection on the device
    /// </summary>
    /// <param name="changes">Entities and cursor</param>
    private void SetupStoredCollection(SyncChangesResponse changes)
    {
        _module.Setup<StoredCollection?>(LocalStore.LoadCollectionFunction)
               .SetResult(new StoredCollection
                          {
                              Changes = changes,
                              Format = LocalStore.Format
                          });
    }

    #endregion // Methods
}