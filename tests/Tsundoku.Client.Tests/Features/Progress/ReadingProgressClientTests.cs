using System.Net;
using System.Net.Http.Headers;

using Microsoft.Extensions.DependencyInjection;

using Tsundoku.Client.Features.Progress;
using Tsundoku.Client.Features.Sync;
using Tsundoku.Client.Tests.Features.Sync;
using Tsundoku.Client.Tests.Infrastructure;

namespace Tsundoku.Client.Tests.Features.Progress;

/// <summary>
/// Tests how the answers about the manual synchronization are interpreted and when the new progress is loaded
/// </summary>
public sealed class ReadingProgressClientTests : ClientTestContext
{
    #region Constants

    /// <summary>
    /// Path of the manual synchronization
    /// </summary>
    private const string SyncPath = "/api/anilist/sync";

    #endregion // Constants

    #region Properties

    /// <summary>
    /// Client under test
    /// </summary>
    private ReadingProgressClient Client => Services.GetRequiredService<ReadingProgressClient>();

    #endregion // Properties

    #region Methods

    /// <summary>
    /// After a success, the new progress is loaded into the store
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task SuccessPullsChanges()
    {
        var progress = SyncTestData.CreateReadingProgress(Guid.CreateVersion7());

        Server.Respond(HttpMethod.Post, SyncPath, HttpStatusCode.NoContent);
        Server.Respond(HttpMethod.Get, CollectionServerStub.ChangesPath, HttpStatusCode.OK, SyncTestData.CreateChanges(1, progress));

        var result = await Client.SyncAsync();

        Assert.Equal(ProgressSyncStatus.Synchronized, result.Status);
        Assert.Equal([progress], Services.GetRequiredService<CollectionStore>().GetReadingProgress());
        Assert.Equal([(HttpMethod.Post, SyncPath), (HttpMethod.Get, CollectionServerStub.ChangesPath)], Server.Requests.Select(request => (request.Method, request.Path)));
    }

    /// <summary>
    /// A success whose progress cannot be loaded is told apart
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task FailedPullIsReported()
    {
        Server.Respond(HttpMethod.Post, SyncPath, HttpStatusCode.NoContent);
        Server.Fail(HttpMethod.Get, CollectionServerStub.ChangesPath);

        Assert.Equal(ProgressSyncStatus.NotLoaded, (await Client.SyncAsync()).Status);
    }

    /// <summary>
    /// Every failure has a status of its own, and nothing is loaded after it
    /// </summary>
    /// <param name="statusCode">Status code of the answer</param>
    /// <param name="retryAfter">Seconds in the header <c>Retry-After</c></param>
    /// <param name="expected">Expected status</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(HttpStatusCode.Conflict, null, ProgressSyncStatus.NotLinked)]
    [InlineData(HttpStatusCode.TooManyRequests, 42, ProgressSyncStatus.TooRecent)]
    [InlineData(HttpStatusCode.TooManyRequests, null, ProgressSyncStatus.Failed)]
    [InlineData(HttpStatusCode.ServiceUnavailable, 300, ProgressSyncStatus.RateLimited)]
    [InlineData(HttpStatusCode.ServiceUnavailable, null, ProgressSyncStatus.Failed)]
    [InlineData(HttpStatusCode.BadGateway, null, ProgressSyncStatus.AniListFailed)]
    [InlineData(HttpStatusCode.InternalServerError, null, ProgressSyncStatus.Failed)]
    [InlineData(HttpStatusCode.OK, null, ProgressSyncStatus.Failed)]
    public async Task FailureIsReported(HttpStatusCode statusCode, int? retryAfter, ProgressSyncStatus expected)
    {
        Server.Respond(HttpMethod.Post,
                       SyncPath,
                       _ =>
                       {
                           var response = new HttpResponseMessage(statusCode);

                           if (retryAfter is { } seconds)
                           {
                               response.Headers.RetryAfter = new RetryConditionHeaderValue(TimeSpan.FromSeconds(seconds));
                           }

                           return response;
                       });

        var result = await Client.SyncAsync();

        Assert.Equal((expected, retryAfter), (result.Status, (int?)result.RetryAfter?.TotalSeconds));
        Assert.Equal([SyncPath], Server.Requests.Select(request => request.Path));
    }

    /// <summary>
    /// A missing answer and a timeout count as a failure
    /// </summary>
    /// <param name="isTimeout">Whether the request times out</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task MissingAnswerFails(bool isTimeout)
    {
        Server.Respond(HttpMethod.Post,
                       SyncPath,
                       _ => throw (isTimeout
                                       ? new TaskCanceledException()
                                       : new HttpRequestException("The server cannot be reached.")));

        Assert.Equal(ProgressSyncStatus.Failed, (await Client.SyncAsync()).Status);
        Assert.Equal([SyncPath], Server.Requests.Select(request => request.Path));
    }

    #endregion // Methods
}