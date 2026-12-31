using System.Text.Json;

using Microsoft.Extensions.DependencyInjection;

using Tsundoku.Server.Features.AniList;
using Tsundoku.Shared.Features.AniList;
using Tsundoku.Shared.Features.Series;

namespace Tsundoku.Server.Tests.Features.AniList;

/// <summary>
/// Tests the queries and the mapping of <see cref="AniListClient"/>
/// </summary>
public sealed class AniListClientTests : IAsyncDisposable
{
    #region Fields

    /// <summary>
    /// Stubbed AniList
    /// </summary>
    private readonly FakeAniListServer _server = new();

    /// <summary>
    /// Services of the client
    /// </summary>
    private readonly ServiceProvider _services;

    /// <summary>
    /// Client under test
    /// </summary>
    private readonly AniListClient _client;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="AniListClientTests"/> class
    /// </summary>
    public AniListClientTests()
    {
        var services = new ServiceCollection();

        services.AddTsundokuAniList();
        _server.ConfigureClient(services);

        _services = services.BuildServiceProvider();
        _client = _services.GetRequiredService<AniListClient>();
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// The matches are mapped to the terms of Tsundoku
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task SearchReturnsMappedResults()
    {
        _server.Respond(200, FakeAniListServer.SearchResult);

        var result = await _client.SearchAsync("query", TestContext.Current.CancellationToken);

        Assert.Collection(result,
                          media =>
                          {
                              Assert.Equal(1, media.Id);
                              Assert.Equal(SeriesType.Manga, media.Type);
                              Assert.Equal(AniListMediaFormat.Manga, media.Format);
                              Assert.Equal("Romaji 1", media.TitleRomaji);
                              Assert.Equal("English 1", media.TitleEnglish);
                              Assert.Equal("Native 1", media.TitleNative);
                              Assert.Equal("/api/anilist/covers/large/bx1-AbC123.jpg", media.CoverImageUrl);
                              Assert.Equal(12, media.VolumeCount);
                              Assert.Equal(PublicationStatus.Finished, media.PublicationStatus);
                          },
                          media =>
                          {
                              Assert.Equal(2, media.Id);
                              Assert.Equal(SeriesType.LightNovel, media.Type);
                              Assert.Equal(AniListMediaFormat.Novel, media.Format);
                              Assert.Equal("Romaji 2", media.TitleRomaji);
                              Assert.Null(media.TitleEnglish);
                              Assert.Null(media.TitleNative);
                              Assert.Equal("/api/anilist/covers/medium/2.png", media.CoverImageUrl);
                              Assert.Null(media.VolumeCount);
                              Assert.Equal(PublicationStatus.Releasing, media.PublicationStatus);
                          },
                          media =>
                          {
                              Assert.Equal(3, media.Id);
                              Assert.Equal(SeriesType.Manga, media.Type);
                              Assert.Equal(AniListMediaFormat.OneShot, media.Format);
                              Assert.Null(media.TitleRomaji);
                              Assert.Equal("Native 3", media.TitleNative);
                              Assert.Null(media.CoverImageUrl);
                              Assert.Equal(1, media.VolumeCount);
                          });
    }

    /// <summary>
    /// The first cover address in the known format is used, and a media without one is returned without a cover
    /// </summary>
    /// <param name="extraLarge">Address of the largest version</param>
    /// <param name="large">Address of the large version</param>
    /// <param name="expected">Expected path of the cover</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData("https://example.com/1-xl.jpg", "https://s4.anilist.co/file/anilistcdn/media/manga/cover/medium/1.jpg", "/api/anilist/covers/medium/1.jpg")]
    [InlineData("https://example.com/1-xl.jpg", "https://example.com/1-l.jpg", null)]
    public async Task UnrecognizedCoverIsSkipped(string extraLarge, string large, string? expected)
    {
        _server.Respond(200, $$$"""{ "data": { "Page": { "media": [{ "id": 1, "format": "MANGA", "coverImage": { "extraLarge": "{{{extraLarge}}}", "large": "{{{large}}}" } }] } } }""");

        var media = Assert.Single(await _client.SearchAsync("query", TestContext.Current.CancellationToken));

        Assert.Equal(1, media.Id);
        Assert.Equal(expected, media.CoverImageUrl);
    }

    /// <summary>
    /// The search is limited to the supported formats and passes the search text as a variable
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task SearchRequestsMangaFormats()
    {
        const string searchText = "\"quoted\" text";

        _server.Respond(200, FakeAniListServer.EmptyResult);

        await _client.SearchAsync(searchText, TestContext.Current.CancellationToken);

        var request = Assert.Single(_server.Requests);

        Assert.Equal("POST", request.Method);
        Assert.NotNull(request.Body);

        using (var body = JsonDocument.Parse(request.Body))
        {
            var query = body.RootElement.GetProperty("query").GetString();

            Assert.Equal(searchText, body.RootElement.GetProperty("variables").GetProperty("search").GetString());
            Assert.Contains("type: MANGA", query, StringComparison.Ordinal);
            Assert.Contains("format_in: [MANGA, NOVEL, ONE_SHOT]", query, StringComparison.Ordinal);
            Assert.DoesNotContain("quoted", query, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// Every publication status of AniList is mapped, and an unknown one is reported as unknown
    /// </summary>
    /// <param name="status">Status returned by AniList</param>
    /// <param name="expected">Expected status</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData("NOT_YET_RELEASED", PublicationStatus.NotYetReleased)]
    [InlineData("RELEASING", PublicationStatus.Releasing)]
    [InlineData("FINISHED", PublicationStatus.Finished)]
    [InlineData("HIATUS", PublicationStatus.Hiatus)]
    [InlineData("CANCELLED", PublicationStatus.Cancelled)]
    [InlineData("SOMETHING_NEW", null)]
    public async Task StatusIsMapped(string status, PublicationStatus? expected)
    {
        _server.Respond(200, $$$"""{ "data": { "Media": { "id": 1, "format": "MANGA", "status": "{{{status}}}" } } }""");

        var media = await _client.GetMediaAsync(1, TestContext.Current.CancellationToken);

        Assert.NotNull(media);
        Assert.Equal(expected, media.PublicationStatus);
    }

    /// <summary>
    /// A search without matches returns an empty list
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task SearchWithoutHitsReturnsEmptyList()
    {
        _server.Respond(200, FakeAniListServer.EmptyResult);

        Assert.Empty(await _client.SearchAsync("query", TestContext.Current.CancellationToken));
    }

    /// <summary>
    /// An empty entry in the list of matches is skipped without affecting the others
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task SearchSkipsEmptyEntries()
    {
        _server.Respond(200, """{ "data": { "Page": { "media": [{ "id": 1, "format": "MANGA" }, null, { "id": 2, "format": "NOVEL" }] } } }""");

        var result = await _client.SearchAsync("query", TestContext.Current.CancellationToken);

        Assert.Equal([1, 2], result.Select(media => media.Id));
    }

    /// <summary>
    /// A single media is requested by its identifier and mapped
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task GetMediaReturnsMappedMedia()
    {
        _server.Respond(200, """{ "data": { "Media": { "id": 42, "title": { "romaji": "Romaji" }, "format": "NOVEL", "status": "HIATUS", "volumes": 3 } } }""");

        var media = await _client.GetMediaAsync(42, TestContext.Current.CancellationToken);

        Assert.NotNull(media);
        Assert.Equal(42, media.Id);
        Assert.Equal(SeriesType.LightNovel, media.Type);
        Assert.Equal("Romaji", media.TitleRomaji);
        Assert.Equal(3, media.VolumeCount);

        var request = Assert.Single(_server.Requests);

        Assert.NotNull(request.Body);

        using (var body = JsonDocument.Parse(request.Body))
        {
            Assert.Equal(42, body.RootElement.GetProperty("variables").GetProperty("id").GetInt32());
            Assert.Contains("format_in: [MANGA, NOVEL, ONE_SHOT]", body.RootElement.GetProperty("query").GetString(), StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// An identifier AniList does not know is not a failure
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task GetMediaReturnsNullForUnknownId()
    {
        _server.Respond(404, """{ "errors": [{ "message": "Not Found.", "status": 404 }], "data": { "Media": null } }""");

        Assert.Null(await _client.GetMediaAsync(1, TestContext.Current.CancellationToken));
    }

    /// <summary>
    /// The account of an access token is requested with this token and mapped
    /// </summary>
    /// <param name="avatar">Avatar in the response</param>
    /// <param name="expectedAvatarUrl">Expected address of the avatar</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData("""{ "large": "https://s4.anilist.co/file/anilistcdn/user/avatar/large/b7.png" }""", "https://s4.anilist.co/file/anilistcdn/user/avatar/large/b7.png")]
    [InlineData("""{ "large": null }""", null)]
    [InlineData("null", null)]
    public async Task GetViewerReturnsAccount(string avatar, string? expectedAvatarUrl)
    {
        _server.Respond(200, $$$"""{ "data": { "Viewer": { "id": 7, "name": "Alice", "avatar": {{{avatar}}} } } }""");

        var account = await _client.GetViewerAsync("access-token", TestContext.Current.CancellationToken);

        Assert.Equal((7, "Alice", expectedAvatarUrl), (account.Id, account.Name, account.AvatarUrl));

        var request = Assert.Single(_server.Requests);

        Assert.NotNull(request.Headers);
        Assert.Equal("Bearer access-token", Assert.Single(request.Headers["Authorization"]));
        Assert.Contains("Viewer", request.Body, StringComparison.Ordinal);
    }

    /// <summary>
    /// The queries that need no account are sent without an access token
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task QueriesForMediaCarryNoToken()
    {
        _server.Respond(200, """{ "data": { "Viewer": { "id": 7, "name": "Alice" } } }""");
        _server.Respond(200, FakeAniListServer.EmptyResult);
        _server.Respond(200, """{ "data": { "Media": { "id": 42, "format": "MANGA" } } }""");

        await _client.GetViewerAsync("access-token", TestContext.Current.CancellationToken);
        await _client.SearchAsync("query", TestContext.Current.CancellationToken);
        await _client.GetMediaAsync(42, TestContext.Current.CancellationToken);

        Assert.Equal([true, false, false], _server.Requests.Select(request => request.Headers?.ContainsKey("Authorization")));
    }

    /// <summary>
    /// A rejected token and a response without an account are reported as a failure of AniList
    /// </summary>
    /// <param name="statusCode">Status code of the response</param>
    /// <param name="body">Body of the response</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(401, """{ "errors": [{ "message": "Invalid token", "status": 401 }], "data": null }""")]
    [InlineData(200, """{ "data": { "Viewer": null } }""")]
    [InlineData(200, """{ "data": { "Viewer": { "id": 7 } } }""")]
    public async Task UnavailableViewerIsReported(int statusCode, string body)
    {
        _server.Respond(statusCode, body);

        await Assert.ThrowsAsync<AniListException>(() => _client.GetViewerAsync("access-token", TestContext.Current.CancellationToken));

        Assert.Single(_server.Requests);
    }

    /// <summary>
    /// A response the client cannot use is reported as a failure of AniList
    /// </summary>
    /// <param name="statusCode">Status code of the response</param>
    /// <param name="body">Body of the response</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(400, """{ "errors": [{ "message": "Syntax Error" }] }""")]
    [InlineData(200, "<html></html>")]
    [InlineData(200, """{ "data": null }""")]
    [InlineData(200, """{ "data": { "Page": { "media": [{ "id": 1, "format": "MUSIC" }] } } }""")]
    public async Task InvalidResponseIsReported(int statusCode, string body)
    {
        _server.Respond(statusCode, body);

        var exception = await Assert.ThrowsAsync<AniListException>(() => _client.SearchAsync("query", TestContext.Current.CancellationToken));

        Assert.Null(exception.RetryAfter);
        Assert.Single(_server.Requests);
    }

    #endregion // Methods

    #region IAsyncDisposable

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        await _services.DisposeAsync();

        _server.Dispose();
    }

    #endregion // IAsyncDisposable
}