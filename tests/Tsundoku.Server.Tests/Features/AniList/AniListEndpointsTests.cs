using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

using Tsundoku.Server.Features.AniList;
using Tsundoku.Server.Features.Covers;

namespace Tsundoku.Server.Tests.Features.AniList;

/// <summary>
/// Tests the responses of the AniList endpoints without the rest of the application
/// </summary>
public sealed class AniListEndpointsTests : IAsyncLifetime
{
    #region Constants

    /// <summary>
    /// Path and query string of a search
    /// </summary>
    private const string SearchPath = "/api/anilist/search?query=text";

    /// <summary>
    /// Path of a medium
    /// </summary>
    private const string MediaPath = "/api/anilist/media/42";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Stubbed AniList
    /// </summary>
    private readonly FakeAniListServer _server = new();

    /// <summary>
    /// Clock of the application
    /// </summary>
    private readonly FakeTimeProvider _timeProvider = new();

    /// <summary>
    /// Application with the AniList endpoints
    /// </summary>
    private readonly WebApplication _application;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="AniListEndpointsTests"/> class
    /// </summary>
    public AniListEndpointsTests()
    {
        var builder = WebApplication.CreateSlimBuilder();

        builder.WebHost.UseTestServer();
        builder.Services.AddSingleton<TimeProvider>(_timeProvider);
        builder.Services.AddTsundokuCovers();
        builder.Services.AddTsundokuAniList();
        _server.ConfigureClient(builder.Services);

        _application = builder.Build();
        _application.MapGroup("/api")
                    .MapAniListEndpoints();
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// The matches are returned with readable enum values
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task SearchReturnsResults()
    {
        _server.Respond(200, FakeAniListServer.SearchResult);

        using (var response = await SearchAsync("?query=%20text%20"))
        {
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);

            var result = await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);

            Assert.Equal(3, result.GetArrayLength());
            Assert.Equal("LightNovel", result[1].GetProperty("type").GetString());
            Assert.Equal("Novel", result[1].GetProperty("format").GetString());
            Assert.Equal("Releasing", result[1].GetProperty("publicationStatus").GetString());
        }

        var request = Assert.Single(_server.Requests);

        Assert.Contains("\"search\":\"text\"", request.Body, StringComparison.Ordinal);
    }

    /// <summary>
    /// A search without a search text is rejected without contacting AniList
    /// </summary>
    /// <param name="queryString">Query string of the request</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData("")]
    [InlineData("?query=")]
    [InlineData("?query=%20%20")]
    public async Task BlankQueryIsRejected(string queryString)
    {
        using (var response = await SearchAsync(queryString))
        {
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        Assert.Empty(_server.Requests);
    }

    /// <summary>
    /// A medium is requested by its identifier and returned with the path of its cover
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task MediaIsReturned()
    {
        _server.Respond(200, """{ "data": { "Media": { "id": 42, "format": "MANGA", "title": { "romaji": "Romaji" }, "coverImage": { "extraLarge": "https://s4.anilist.co/file/anilistcdn/media/manga/cover/large/bx42-AbC123.jpg" } } } }""");

        using (var response = await GetAsync(MediaPath))
        {
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);

            var result = await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);

            Assert.Equal(42, result.GetProperty("id").GetInt32());
            Assert.Equal("/api/anilist/covers/large/bx42-AbC123.jpg", result.GetProperty("coverImageUrl").GetString());
        }

        var request = Assert.Single(_server.Requests);

        Assert.Contains("\"id\":42", request.Body, StringComparison.Ordinal);
    }

    /// <summary>
    /// A medium AniList does not know is not found, which is not a failure of AniList
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task UnknownMediaIsNotFound()
    {
        _server.Respond(404, """{ "errors": [{ "message": "Not Found.", "status": 404 }], "data": { "Media": null } }""");

        using (var response = await GetAsync(MediaPath))
        {
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        }

        Assert.Single(_server.Requests);
    }

    /// <summary>
    /// The caller learns how long the rate limit lasts
    /// </summary>
    /// <param name="path">Path and query string of the request</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(SearchPath)]
    [InlineData(MediaPath)]
    public async Task RateLimitIsReported(string path)
    {
        _server.RespondTooManyRequests("300");

        using (var response = await GetAsync(path))
        {
            Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
            Assert.Equal(TimeSpan.FromSeconds(300), response.Headers.RetryAfter?.Delta);
        }
    }

    /// <summary>
    /// A fraction of a second is rounded up, so the caller does not repeat the request before the rate limit ends
    /// </summary>
    /// <param name="path">Path and query string of the request</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(SearchPath)]
    [InlineData(MediaPath)]
    public async Task RemainingRateLimitIsRoundedUp(string path)
    {
        _server.RespondTooManyRequests("300");

        using (var response = await GetAsync(path))
        {
            Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        }

        _timeProvider.Advance(TimeSpan.FromMilliseconds(10_700));

        using (var response = await GetAsync(path))
        {
            Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
            Assert.Equal(TimeSpan.FromSeconds(290), response.Headers.RetryAfter?.Delta);
        }

        Assert.Single(_server.Requests);
    }

    /// <summary>
    /// Any other failure of AniList is reported as a failure of the upstream server
    /// </summary>
    /// <param name="path">Path and query string of the request</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(SearchPath)]
    [InlineData(MediaPath)]
    public async Task AniListFailureIsReported(string path)
    {
        _server.Respond(400, string.Empty);

        using (var response = await GetAsync(path))
        {
            Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
            Assert.Null(response.Headers.RetryAfter);
        }
    }

    /// <summary>
    /// Calls the search endpoint
    /// </summary>
    /// <param name="queryString">Query string of the request</param>
    /// <returns>The response</returns>
    private Task<HttpResponseMessage> SearchAsync(string queryString)
    {
        return GetAsync("/api/anilist/search" + queryString);
    }

    /// <summary>
    /// Calls an endpoint
    /// </summary>
    /// <param name="path">Path and query string of the request</param>
    /// <returns>The response</returns>
    private async Task<HttpResponseMessage> GetAsync(string path)
    {
        using (var client = _application.GetTestClient())
        {
            return await client.GetAsync(path, TestContext.Current.CancellationToken);
        }
    }

    #endregion // Methods

    #region IAsyncLifetime

    /// <inheritdoc/>
    public async ValueTask InitializeAsync()
    {
        await _application.StartAsync(TestContext.Current.CancellationToken);
    }

    #endregion // IAsyncLifetime

    #region IAsyncDisposable

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        await _application.DisposeAsync();

        _server.Dispose();
    }

    #endregion // IAsyncDisposable
}