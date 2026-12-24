using System.Net;
using System.Net.Http.Headers;

using Microsoft.Extensions.DependencyInjection;

using Tsundoku.Client.Features.AniList;
using Tsundoku.Client.Tests.Infrastructure;
using Tsundoku.Shared.Features.AniList;
using Tsundoku.Shared.Features.Series;

namespace Tsundoku.Client.Tests.Features.AniList;

/// <summary>
/// Tests how the answers of the server are interpreted
/// </summary>
public sealed class AniListSearchClientTests : ClientTestContext
{
    #region Constants

    /// <summary>
    /// Path of the search
    /// </summary>
    private const string SearchPath = "/api/anilist/search";

    /// <summary>
    /// Path of a cover
    /// </summary>
    private const string CoverPath = "/api/anilist/covers/large/bx1.jpg";

    /// <summary>
    /// Path of a medium
    /// </summary>
    private const string MediaPath = "/api/anilist/media/7";

    #endregion // Constants

    #region Properties

    /// <summary>
    /// Client under test
    /// </summary>
    private AniListSearchClient Client => Services.GetRequiredService<AniListSearchClient>();

    #endregion // Properties

    #region Methods

    /// <summary>
    /// The matches of a successful search are returned
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task MatchesAreReturned()
    {
        Server.Respond(HttpMethod.Get,
                       SearchPath,
                       HttpStatusCode.OK,
                       new[]
                       {
                           new AniListMediaResponse
                           {
                               Id = 7,
                               Type = SeriesType.LightNovel,
                               Format = AniListMediaFormat.Novel
                           }
                       });

        var result = await Client.SearchAsync("text");

        Assert.Equal(AniListSearchStatus.Succeeded, result.Status);
        Assert.Equal(7, Assert.Single(result.Media).Id);
    }

    /// <summary>
    /// Only an answer that names a waiting time counts as a rate limit, every other error as a failure
    /// </summary>
    /// <param name="statusCode">Status code of the answer</param>
    /// <param name="hasRetryAfter">Whether the answer names a waiting time</param>
    /// <param name="expected">Expected outcome</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(HttpStatusCode.ServiceUnavailable, true, AniListSearchStatus.RateLimited)]
    [InlineData(HttpStatusCode.ServiceUnavailable, false, AniListSearchStatus.Failed)]
    [InlineData(HttpStatusCode.BadGateway, false, AniListSearchStatus.Failed)]
    [InlineData(HttpStatusCode.BadRequest, false, AniListSearchStatus.Failed)]
    public async Task SearchErrorsAreDistinguished(HttpStatusCode statusCode, bool hasRetryAfter, AniListSearchStatus expected)
    {
        Server.Respond(HttpMethod.Get,
                       SearchPath,
                       _ =>
                       {
                           var response = new HttpResponseMessage(statusCode);

                           if (hasRetryAfter)
                           {
                               response.Headers.RetryAfter = new RetryConditionHeaderValue(TimeSpan.FromSeconds(30));
                           }

                           return response;
                       });

        var result = await Client.SearchAsync("text");

        Assert.Equal(expected, result.Status);
        Assert.Empty(result.Media);
    }

    /// <summary>
    /// An answer that is no list of matches counts as a failure
    /// </summary>
    /// <param name="body">Body of the answer</param>
    /// <param name="mediaType">Media type of the answer</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData("<html></html>", "application/json")]
    [InlineData("<html></html>", "text/html")]
    [InlineData("null", "application/json")]
    public async Task UnusableSearchAnswerFails(string body, string mediaType)
    {
        Server.Respond(HttpMethod.Get,
                       SearchPath,
                       _ => new HttpResponseMessage(HttpStatusCode.OK)
                            {
                                Content = new StringContent(body, null, mediaType)
                            });

        Assert.Equal(AniListSearchStatus.Failed, (await Client.SearchAsync("text")).Status);
    }

    /// <summary>
    /// A missing answer and a timeout count as a failure of both requests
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

        Server.Respond(HttpMethod.Get, SearchPath, Throw);
        Server.RespondToPrefix(HttpMethod.Put, CoverPath, Throw);

        Assert.Equal(AniListSearchStatus.Failed, (await Client.SearchAsync("text")).Status);
        Assert.Equal(CoverStoreStatus.Failed, await Client.StoreCoverAsync(CoverPath, Guid.CreateVersion7()));
    }

    /// <summary>
    /// The status code tells whether the cover is stored, cannot be stored, or whether this is unknown
    /// </summary>
    /// <param name="statusCode">Status code of the answer</param>
    /// <param name="expected">Expected outcome</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(HttpStatusCode.Created, CoverStoreStatus.Stored)]
    [InlineData(HttpStatusCode.NoContent, CoverStoreStatus.Stored)]
    [InlineData(HttpStatusCode.NotFound, CoverStoreStatus.Unavailable)]
    [InlineData(HttpStatusCode.Conflict, CoverStoreStatus.Unavailable)]
    [InlineData(HttpStatusCode.BadGateway, CoverStoreStatus.Unavailable)]
    [InlineData(HttpStatusCode.InternalServerError, CoverStoreStatus.Failed)]
    public async Task CoverAnswersAreDistinguished(HttpStatusCode statusCode, CoverStoreStatus expected)
    {
        var id = Guid.CreateVersion7();

        Server.Respond(HttpMethod.Put, $"{CoverPath}/{id}", statusCode);

        Assert.Equal(expected, await Client.StoreCoverAsync(CoverPath, id));

        var request = Assert.Single(Server.Requests);

        Assert.Equal((HttpMethod.Put, $"{CoverPath}/{id}", null), (request.Method, request.Path, request.Body));
    }

    /// <summary>
    /// The current cover of a medium is looked up and stored under the identifier
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task CoverOfMediaIsStored()
    {
        var id = Guid.CreateVersion7();

        Server.Respond(HttpMethod.Get, MediaPath, HttpStatusCode.OK, CreateMedia(CoverPath));
        Server.Respond(HttpMethod.Put, $"{CoverPath}/{id}", HttpStatusCode.Created);

        Assert.Equal(CoverStoreStatus.Stored, await Client.StoreCoverOfMediaAsync(7, id));
        Assert.Equal([(HttpMethod.Get, MediaPath), (HttpMethod.Put, $"{CoverPath}/{id}")], Server.Requests.Select(request => (request.Method, request.Path)));
    }

    /// <summary>
    /// If AniList does not know the medium or has no cover for it, there is nothing to store
    /// </summary>
    /// <param name="isKnown">Whether AniList knows the medium</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task MissingCoverOfMediaIsUnavailable(bool isKnown)
    {
        if (isKnown)
        {
            Server.Respond(HttpMethod.Get, MediaPath, HttpStatusCode.OK, CreateMedia(null));
        }
        else
        {
            Server.Respond(HttpMethod.Get, MediaPath, HttpStatusCode.NotFound);
        }

        Assert.Equal(CoverStoreStatus.Unavailable, await Client.StoreCoverOfMediaAsync(7, Guid.CreateVersion7()));
        Assert.Equal(HttpMethod.Get, Assert.Single(Server.Requests).Method);
    }

    /// <summary>
    /// A failed lookup says nothing about the cover, so it is reported as a failure and nothing is stored
    /// </summary>
    /// <param name="statusCode">Status code of the answer</param>
    /// <param name="body">Body of the answer</param>
    /// <param name="mediaType">Media type of the answer</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(HttpStatusCode.ServiceUnavailable, "", "text/plain")]
    [InlineData(HttpStatusCode.BadGateway, "", "text/plain")]
    [InlineData(HttpStatusCode.OK, "<html></html>", "application/json")]
    [InlineData(HttpStatusCode.OK, "<html></html>", "text/html")]
    [InlineData(HttpStatusCode.OK, "null", "application/json")]
    public async Task FailedLookupIsReported(HttpStatusCode statusCode, string body, string mediaType)
    {
        Server.Respond(HttpMethod.Get,
                       MediaPath,
                       _ => new HttpResponseMessage(statusCode)
                            {
                                Content = new StringContent(body, null, mediaType)
                            });

        Assert.Equal(CoverStoreStatus.Failed, await Client.StoreCoverOfMediaAsync(7, Guid.CreateVersion7()));
        Assert.Equal(HttpMethod.Get, Assert.Single(Server.Requests).Method);
    }

    /// <summary>
    /// A missing answer and a timeout of the lookup are reported as a failure, and nothing is stored
    /// </summary>
    /// <param name="isTimeout">Whether the request times out</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task UnansweredLookupIsReported(bool isTimeout)
    {
        Server.Respond(HttpMethod.Get,
                       MediaPath,
                       _ => throw (isTimeout
                                       ? new TaskCanceledException()
                                       : new HttpRequestException("The server cannot be reached.")));

        Assert.Equal(CoverStoreStatus.Failed, await Client.StoreCoverOfMediaAsync(7, Guid.CreateVersion7()));
        Assert.Equal(HttpMethod.Get, Assert.Single(Server.Requests).Method);
    }

    /// <summary>
    /// Creates the answer to a lookup
    /// </summary>
    /// <param name="coverImageUrl">Path of the cover, or <see langword="null"/> if there is none</param>
    /// <returns>The medium</returns>
    private static AniListMediaResponse CreateMedia(string? coverImageUrl)
    {
        return new AniListMediaResponse
               {
                   Id = 7,
                   Type = SeriesType.Manga,
                   Format = AniListMediaFormat.Manga,
                   CoverImageUrl = coverImageUrl
               };
    }

    #endregion // Methods
}