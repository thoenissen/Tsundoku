using System.Net;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

using Tsundoku.Data;
using Tsundoku.Server.Features.AniList;
using Tsundoku.Server.Features.Covers;
using Tsundoku.Server.Tests.Features.Covers;

namespace Tsundoku.Server.Tests.Features.AniList;

/// <summary>
/// Tests the endpoints serving and storing the covers of search results without the rest of the application
/// </summary>
public sealed class AniListCoverEndpointTests : IAsyncLifetime
{
    #region Constants

    /// <summary>
    /// Address of the cover on AniList
    /// </summary>
    private const string CoverUrl = "https://s4.anilist.co/file/anilistcdn/media/manga/cover/large/bx1-AbC123.jpg";

    /// <summary>
    /// Path of the cover
    /// </summary>
    private const string CoverPath = "/api/anilist/covers/large/bx1-AbC123.jpg";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Stubbed server of AniList's covers
    /// </summary>
    private readonly FakeCoverServer _server = new();

    /// <summary>
    /// Application with the AniList endpoints
    /// </summary>
    private readonly WebApplication _application;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="AniListCoverEndpointTests"/> class
    /// </summary>
    public AniListCoverEndpointTests()
    {
        var builder = WebApplication.CreateSlimBuilder();

        builder.WebHost.UseTestServer();
        builder.Services.AddTsundokuCovers();
        builder.Services.AddTsundokuAniList();
        builder.Services.AddDbContext<TsundokuDbContext>(options => options.UseTsundokuDatabase("Host=localhost;Database=unused"));
        _server.ConfigureClient(builder.Services);

        _application = builder.Build();
        _application.MapGroup("/api")
                    .MapAniListEndpoints();
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// The image is returned and may be kept by the browser
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task CoverIsServed()
    {
        var data = CoverTestImages.CreateJpeg();

        _server.Respond(CoverUrl, "image/jpeg", data);

        using (var response = await GetAsync(CoverPath))
        {
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal("image/jpeg", response.Content.Headers.ContentType?.ToString());
            Assert.Equal(data, await response.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken));
            Assert.Equal("same-origin", Assert.Single(response.Headers.GetValues("Cross-Origin-Resource-Policy")));

            var cacheControl = response.Headers.CacheControl;

            Assert.NotNull(cacheControl);
            Assert.True(cacheControl.Private);
            Assert.Equal(TimeSpan.FromDays(30), cacheControl.MaxAge);
            Assert.Empty(cacheControl.Extensions);
        }
    }

    /// <summary>
    /// A cover is downloaded from AniList only once
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task RepeatedRequestsDownloadOnce()
    {
        var data = CoverTestImages.CreateJpeg();

        _server.Respond(CoverUrl, "image/jpeg", data);

        for (var attempt = 0; attempt < 3; attempt++)
        {
            using (var response = await GetAsync(CoverPath))
            {
                Assert.Equal(data, await response.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken));
            }
        }

        Assert.Equal([CoverUrl], _server.Requests);
    }

    /// <summary>
    /// A path that names no cover of AniList is not found and causes no download
    /// </summary>
    /// <param name="path">Path below the endpoint</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData("small/1.jpg")]
    [InlineData("large/1")]
    [InlineData("large/..%2F1.jpg")]
    [InlineData("large/1.jpg%0A")]
    [InlineData("https:%2F%2Fexample.com/1.jpg")]
    public async Task OtherPathIsNotFound(string path)
    {
        using (var response = await GetAsync("/api/anilist/covers/" + path))
        {
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            Assert.Null(response.Headers.CacheControl);
        }

        Assert.Empty(_server.Requests);
    }

    /// <summary>
    /// A response of another type is reported as a failure of AniList
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task OtherTypeIsReported()
    {
        _server.Respond(CoverUrl, "text/html", CoverTestImages.CreateJpeg());

        await AssertBadGatewayAsync();
    }

    /// <summary>
    /// An oversized image is reported as a failure of AniList
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task OversizedImageIsReported()
    {
        _server.Respond(CoverUrl, "image/jpeg", CoverTestImages.CreateJpeg(CoverExtensions.MaxImageSize + 1));

        await AssertBadGatewayAsync();
    }

    /// <summary>
    /// A failed download is reported as a failure of AniList
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task FailedDownloadIsReported()
    {
        _server.RespondStatus(CoverUrl, HttpStatusCode.NotFound);

        await AssertBadGatewayAsync();
    }

    /// <summary>
    /// Storing a cover requires an identifier generated like all others
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task StoringWithOtherIdentifierIsRejected()
    {
        Assert.Equal(HttpStatusCode.BadRequest, await StoreAsync(CoverPath, Guid.NewGuid()));
        Assert.Empty(_server.Requests);
    }

    /// <summary>
    /// A path that names no cover of AniList cannot be stored and causes no download
    /// </summary>
    /// <param name="path">Path below the endpoint</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData("small/1.jpg")]
    [InlineData("large/1")]
    [InlineData("large/..%2F1.jpg")]
    public async Task OtherPathCannotBeStored(string path)
    {
        Assert.Equal(HttpStatusCode.NotFound, await StoreAsync("/api/anilist/covers/" + path, Guid.CreateVersion7()));
        Assert.Empty(_server.Requests);
    }

    /// <summary>
    /// Storing a cover that cannot be downloaded is reported as a failure of AniList
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task FailedDownloadIsNotStored()
    {
        _server.RespondStatus(CoverUrl, HttpStatusCode.NotFound);

        Assert.Equal(HttpStatusCode.BadGateway, await StoreAsync(CoverPath, Guid.CreateVersion7()));
        Assert.Equal([CoverUrl], _server.Requests);
    }

    /// <summary>
    /// Requests to store a cover
    /// </summary>
    /// <param name="path">Path of the cover</param>
    /// <param name="id">Identifier of the stored cover</param>
    /// <returns>The status code of the response</returns>
    private async Task<HttpStatusCode> StoreAsync(string path, Guid id)
    {
        using (var client = _application.GetTestClient())
        {
            using (var response = await client.PutAsync($"{path}/{id}", null, TestContext.Current.CancellationToken))
            {
                return response.StatusCode;
            }
        }
    }

    /// <summary>
    /// Checks that the request for the cover is answered with 502 and that the browser does not keep this answer
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task AssertBadGatewayAsync()
    {
        using (var response = await GetAsync(CoverPath))
        {
            Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
            Assert.Null(response.Headers.CacheControl);
        }
    }

    /// <summary>
    /// Sends a request
    /// </summary>
    /// <param name="path">Path</param>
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