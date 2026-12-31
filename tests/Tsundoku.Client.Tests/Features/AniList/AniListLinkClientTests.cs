using System.Net;

using Microsoft.Extensions.DependencyInjection;

using Tsundoku.Client.Features.AniList;
using Tsundoku.Client.Features.Sync;
using Tsundoku.Client.Tests.Features.Sync;
using Tsundoku.Client.Tests.Infrastructure;
using Tsundoku.Shared.Features.AniList;

namespace Tsundoku.Client.Tests.Features.AniList;

/// <summary>
/// Tests how the answers of the server about the AniList link are interpreted
/// </summary>
public sealed class AniListLinkClientTests : ClientTestContext
{
    #region Constants

    /// <summary>
    /// Path of the link
    /// </summary>
    private const string LinkPath = "/api/anilist/link";

    #endregion // Constants

    #region Properties

    /// <summary>
    /// Client under test
    /// </summary>
    private AniListLinkClient Client => Services.GetRequiredService<AniListLinkClient>();

    #endregion // Properties

    #region Methods

    /// <summary>
    /// The linked account of a successful answer is returned
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task LinkIsReturned()
    {
        var expiresAt = new DateTimeOffset(2027, 12, 31, 12, 0, 0, TimeSpan.Zero);
        var avatarImageId = Guid.CreateVersion7();

        Server.Respond(HttpMethod.Get,
                       LinkPath,
                       HttpStatusCode.OK,
                       new AniListLinkResponse
                       {
                           IsConfigured = true,
                           Account = new AniListLinkedAccountResponse
                                     {
                                         UserName = "Alice",
                                         AvatarImageId = avatarImageId,
                                         ExpiresAt = expiresAt
                                     }
                       });

        var link = await Client.GetAsync();

        Assert.NotNull(link?.Account);
        Assert.True(link.IsConfigured);
        Assert.Equal(("Alice", avatarImageId, expiresAt), (link.Account.UserName, link.Account.AvatarImageId, link.Account.ExpiresAt));
    }

    /// <summary>
    /// The address at AniList is returned after a link was started
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task AuthorizationUrlIsReturned()
    {
        Server.Respond(HttpMethod.Post,
                       LinkPath,
                       HttpStatusCode.OK,
                       new AniListLinkStartResponse
                       {
                           AuthorizationUrl = "https://anilist.co/api/v2/oauth/authorize"
                       });

        Assert.Equal("https://anilist.co/api/v2/oauth/authorize", await Client.StartAsync());
    }

    /// <summary>
    /// The successful removal has no body, and the progress the server has deleted disappears from the collection as well
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task RemovalUpdatesCollection()
    {
        var store = Services.GetRequiredService<CollectionStore>();
        var progress = SyncTestData.CreateReadingProgress(Guid.CreateVersion7());

        store.ApplyChanges(SyncTestData.CreateChanges(1, progress), []);

        Server.Respond(HttpMethod.Delete, LinkPath, HttpStatusCode.NoContent);
        Server.Respond(HttpMethod.Get,
                       CollectionServerStub.ChangesPath,
                       HttpStatusCode.OK,
                       SyncTestData.CreateChanges(2,
                                                  progress with
                                                           {
                                                               Version = 2,
                                                               IsDeleted = true
                                                           }));

        Assert.True(await Client.UnlinkAsync());
        Assert.Empty(store.GetReadingProgress());
        Assert.Equal([LinkPath, CollectionServerStub.ChangesPath], Server.Requests.Select(request => request.Path));
    }

    /// <summary>
    /// The link is removed, even if the changes cannot be loaded afterwards
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task FailedPullKeepsRemoval()
    {
        Server.Respond(HttpMethod.Delete, LinkPath, HttpStatusCode.NoContent);
        Server.Fail(HttpMethod.Get, CollectionServerStub.ChangesPath);

        Assert.True(await Client.UnlinkAsync());
    }

    /// <summary>
    /// After a failed removal nothing is loaded
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task FailedRemovalLoadsNothing()
    {
        Server.Respond(HttpMethod.Delete, LinkPath, HttpStatusCode.InternalServerError);

        Assert.False(await Client.UnlinkAsync());
        Assert.Equal([LinkPath], Server.Requests.Select(request => request.Path));
    }

    /// <summary>
    /// An error and an unexpected body count as a failure
    /// </summary>
    /// <param name="statusCode">Status code of the answer</param>
    /// <param name="body">Body of the answer</param>
    /// <param name="mediaType">Media type of the answer</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(HttpStatusCode.OK, "<html></html>", "text/html")]
    [InlineData(HttpStatusCode.OK, "null", "application/json")]
    [InlineData(HttpStatusCode.OK, "{}", "application/json")]
    [InlineData(HttpStatusCode.Conflict, "", "text/plain")]
    [InlineData(HttpStatusCode.InternalServerError, "", "text/plain")]
    public async Task UnusableAnswerFails(HttpStatusCode statusCode, string body, string mediaType)
    {
        HttpResponseMessage Respond(HttpRequestMessage request)
        {
            return new HttpResponseMessage(statusCode)
                   {
                       Content = new StringContent(body, null, mediaType)
                   };
        }

        Server.Respond(HttpMethod.Get, LinkPath, Respond);
        Server.Respond(HttpMethod.Post, LinkPath, Respond);
        Server.Respond(HttpMethod.Delete, LinkPath, Respond);

        Assert.Null(await Client.GetAsync());
        Assert.Null(await Client.StartAsync());
        Assert.Equal(statusCode == HttpStatusCode.OK, await Client.UnlinkAsync());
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
        HttpResponseMessage Throw(HttpRequestMessage request)
        {
            throw isTimeout
                      ? new TaskCanceledException()
                      : new HttpRequestException("The server cannot be reached.");
        }

        Server.Respond(HttpMethod.Get, LinkPath, Throw);
        Server.Respond(HttpMethod.Post, LinkPath, Throw);
        Server.Respond(HttpMethod.Delete, LinkPath, Throw);

        Assert.Null(await Client.GetAsync());
        Assert.Null(await Client.StartAsync());
        Assert.False(await Client.UnlinkAsync());
    }

    #endregion // Methods
}