using System.Net;
using System.Net.Http.Headers;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Tsundoku.Data;
using Tsundoku.Data.Entities;
using Tsundoku.Data.Versioning;
using Tsundoku.Server.Features.Covers;
using Tsundoku.Server.Tests.Features.Account;
using Tsundoku.Server.Tests.Infrastructure;

namespace Tsundoku.Server.Tests.Features.Covers;

/// <summary>
/// Tests storing and serving covers within the whole application
/// </summary>
[Trait("Category", "Integration")]
public sealed class CoverApiTests : IClassFixture<PostgreSqlFixture>, IAsyncLifetime
{
    #region Constants

    /// <summary>
    /// URL of the downloaded cover
    /// </summary>
    private const string CoverUrl = "https://example.com/cover.png";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Fixture providing the database
    /// </summary>
    private readonly PostgreSqlFixture _database;

    /// <summary>
    /// OpenID Connect provider configured for the server
    /// </summary>
    private readonly FakeOidcProvider _provider = new();

    /// <summary>
    /// Stubbed server of the downloaded cover
    /// </summary>
    private readonly FakeCoverServer _server = new();

    /// <summary>
    /// Connection string of the application database
    /// </summary>
    private string _connectionString = string.Empty;

    /// <summary>
    /// Factory that runs the server in memory
    /// </summary>
    private TsundokuApplicationFactory? _baseFactory;

    /// <summary>
    /// Factory that runs the server with the stubbed cover server
    /// </summary>
    private WebApplicationFactory<Program>? _factory;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="CoverApiTests"/> class
    /// </summary>
    /// <param name="database">Fixture providing the database</param>
    public CoverApiTests(PostgreSqlFixture database)
    {
        _database = database;
    }

    #endregion // Constructor

    #region Properties

    /// <summary>
    /// Factory that runs the server with the stubbed cover server
    /// </summary>
    private WebApplicationFactory<Program> Factory => _factory ?? throw new InvalidOperationException("The test is not initialized.");

    #endregion // Properties

    #region Methods

    /// <summary>
    /// A downloaded cover is served from the database like an image element requests it, without the anti-CSRF header
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task DownloadedCoverIsServed()
    {
        var data = CoverTestImages.CreatePng();
        var id = await AddFromUrlAsync(data);

        Assert.Equal(CoverUrl, (await FindStoredAsync(id))?.Source);

        using (var client = await CreateSignedInClientAsync())
        {
            using (var response = await client.GetAsync($"/api/covers/{id}", TestContext.Current.CancellationToken))
            {
                Assert.Equal(HttpStatusCode.OK, response.StatusCode);
                Assert.Equal("image/png", response.Content.Headers.ContentType?.ToString());
                Assert.Equal(data, await response.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken));
                Assert.Equal($"\"{id}\"", response.Headers.ETag?.ToString());
                Assert.Equal("same-origin", Assert.Single(response.Headers.GetValues("Cross-Origin-Resource-Policy")));

                var cacheControl = response.Headers.CacheControl;

                Assert.NotNull(cacheControl);
                Assert.True(cacheControl.Private);
                Assert.Equal(TimeSpan.FromDays(365), cacheControl.MaxAge);
                Assert.Contains(cacheControl.Extensions, extension => extension.Name == "immutable");
            }
        }

        Assert.Single(_server.Requests);
    }

    /// <summary>
    /// A cover the browser already has is not sent again
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task KnownCoverIsNotSentAgain()
    {
        var id = await AddFromUrlAsync(CoverTestImages.CreatePng());

        using (var client = await CreateSignedInClientAsync())
        {
            using (var request = new HttpRequestMessage(HttpMethod.Get, $"/api/covers/{id}"))
            {
                request.Headers.IfNoneMatch.Add(new EntityTagHeaderValue($"\"{id}\""));

                using (var response = await client.SendAsync(request, TestContext.Current.CancellationToken))
                {
                    Assert.Equal(HttpStatusCode.NotModified, response.StatusCode);
                    Assert.Empty(await response.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken));
                }
            }
        }
    }

    /// <summary>
    /// An unknown and a deleted cover are not found, and the browser does not keep this answer
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task MissingCoverIsNotFound()
    {
        var deletedId = await AddFromUrlAsync(CoverTestImages.CreatePng());

        await DeleteAsync(deletedId);

        using (var client = await CreateSignedInClientAsync())
        {
            foreach (var id in new[] { Guid.CreateVersion7(), deletedId })
            {
                using (var response = await client.GetAsync($"/api/covers/{id}", TestContext.Current.CancellationToken))
                {
                    Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
                    Assert.Null(response.Headers.CacheControl);
                    Assert.Null(response.Headers.ETag);
                }
            }
        }
    }

    /// <summary>
    /// Reading and uploading covers requires a signed-in user
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task AnonymousRequestsAreRejected()
    {
        var id = await AddFromUrlAsync(CoverTestImages.CreatePng());
        var uploadId = Guid.CreateVersion7();

        using (var client = CreateClient())
        {
            using (var response = await client.GetAsync($"/api/covers/{id}", TestContext.Current.CancellationToken))
            {
                Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            }

            Assert.Equal(HttpStatusCode.Unauthorized, await UploadAsync(client, uploadId, CoverTestImages.CreateJpeg()));
        }

        Assert.Null(await FindStoredAsync(uploadId));
    }

    /// <summary>
    /// An uploaded cover is served under the identifier the client has chosen
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task UploadedCoverIsServed()
    {
        var id = Guid.CreateVersion7();
        var data = CoverTestImages.CreateJpeg();

        using (var client = await CreateSignedInClientAsync())
        {
            using (var request = CreateUpload(id, data))
            {
                using (var response = await client.SendAsync(request, TestContext.Current.CancellationToken))
                {
                    Assert.Equal(HttpStatusCode.Created, response.StatusCode);
                    Assert.Equal($"/api/covers/{id}", response.Headers.Location?.ToString());
                    Assert.Empty(await response.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken));
                }
            }

            Assert.Equal(data, await client.GetByteArrayAsync($"/api/covers/{id}", TestContext.Current.CancellationToken));
        }

        var stored = await FindStoredAsync(id);

        Assert.NotNull(stored);
        Assert.Equal("image/jpeg", stored.ContentType);
        Assert.Null(stored.Source);
    }

    /// <summary>
    /// Repeating an upload, for example because the response was lost, changes nothing
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task RepeatedUploadIsHarmless()
    {
        var id = Guid.CreateVersion7();
        var data = CoverTestImages.CreateJpeg();

        using (var client = await CreateSignedInClientAsync())
        {
            Assert.Equal(HttpStatusCode.Created, await UploadAsync(client, id, data));

            var first = await FindStoredAsync(id);

            Assert.Equal(HttpStatusCode.NoContent, await UploadAsync(client, id, data));

            var second = await FindStoredAsync(id);

            Assert.NotNull(first);
            Assert.NotNull(second);
            Assert.Equal(first.Version, second.Version);
            Assert.Equal(first.ChangeSequence, second.ChangeSequence);
            Assert.Equal(1, await CountStoredAsync());
        }
    }

    /// <summary>
    /// Another image under an existing identifier is refused, because browsers keep a cover without asking again
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task UploadNeverReplacesStoredData()
    {
        var id = Guid.CreateVersion7();
        var data = CoverTestImages.CreateJpeg();

        using (var client = await CreateSignedInClientAsync())
        {
            Assert.Equal(HttpStatusCode.Created, await UploadAsync(client, id, data));
            Assert.Equal(HttpStatusCode.Conflict, await UploadAsync(client, id, CoverTestImages.CreateJpeg(filler: 2)));
            Assert.Equal(data, await client.GetByteArrayAsync($"/api/covers/{id}", TestContext.Current.CancellationToken));
        }
    }

    /// <summary>
    /// An upload under the identifier of a deleted cover is refused and does not undo the deletion
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task UploadDoesNotRestoreDeletedCover()
    {
        var id = Guid.CreateVersion7();
        var data = CoverTestImages.CreateJpeg();

        using (var client = await CreateSignedInClientAsync())
        {
            Assert.Equal(HttpStatusCode.Created, await UploadAsync(client, id, data));

            await DeleteAsync(id);

            Assert.Equal(HttpStatusCode.Conflict, await UploadAsync(client, id, data));
            Assert.Equal(HttpStatusCode.Conflict, await UploadAsync(client, id, CoverTestImages.CreateJpeg(filler: 2)));
        }

        var stored = await FindStoredAsync(id);

        Assert.NotNull(stored);
        Assert.True(stored.IsDeleted);
        Assert.Equal(data, stored.Data);
    }

    /// <summary>
    /// Of two simultaneous uploads with the same identifier one is stored, and the other one is answered as if it came later
    /// </summary>
    /// <param name="filler">Filler of the competing image, which is stored first</param>
    /// <param name="expected">Expected result of the other upload</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(1, CoverUploadResult.AlreadyStored)]
    [InlineData(2, CoverUploadResult.Conflict)]
    public async Task SimultaneousUploadsStoreOneImage(byte filler, CoverUploadResult expected)
    {
        var id = Guid.CreateVersion7();
        var competitor = CoverTestImages.CreateJpeg(filler: filler);

        await using (var scope = Factory.Services.CreateAsyncScope())
        {
            var interceptor = new BeforeFirstSaveInterceptor(async cancellationToken =>
                                                             {
                                                                 var result = await scope.ServiceProvider
                                                                                         .GetRequiredService<CoverImageService>()
                                                                                         .UploadAsync(id, CoverImageContent.Create("image/jpeg", competitor), cancellationToken);

                                                                 Assert.Equal(CoverUploadResult.Stored, result);
                                                             });
            var builder = new DbContextOptionsBuilder<TsundokuDbContext>();

            builder.UseTsundokuDatabase(_connectionString)
                   .AddInterceptors(interceptor, scope.ServiceProvider.GetRequiredService<VersioningInterceptor>());

            await using (var context = new TsundokuDbContext(builder.Options))
            {
                var service = new CoverImageService(context, scope.ServiceProvider.GetRequiredService<CoverImageDownloader>());

                Assert.Equal(expected, await service.UploadAsync(id, CoverImageContent.Create("image/jpeg", CoverTestImages.CreateJpeg()), TestContext.Current.CancellationToken));
            }
        }

        Assert.Equal(1, await CountStoredAsync());
        Assert.Equal(competitor, (await FindStoredAsync(id))?.Data);
    }

    /// <summary>
    /// A rejected upload stores nothing
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task RejectedUploadIsNotStored()
    {
        using (var client = await CreateSignedInClientAsync())
        {
            Assert.Equal(HttpStatusCode.UnsupportedMediaType, await UploadAsync(client, Guid.CreateVersion7(), "<html></html>"u8.ToArray()));
            Assert.Equal(HttpStatusCode.RequestEntityTooLarge, await UploadAsync(client, Guid.CreateVersion7(), CoverTestImages.CreateJpeg(CoverExtensions.MaxImageSize + 1)));
        }

        Assert.Equal(0, await CountStoredAsync());
    }

    /// <summary>
    /// Unlike reading a cover, uploading one requires the anti-CSRF header
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task UploadWithoutCsrfHeaderIsRejected()
    {
        var id = Guid.CreateVersion7();

        using (var client = await CreateSignedInClientAsync())
        {
            using (var content = CreateContent(CoverTestImages.CreateJpeg()))
            {
                using (var response = await client.PutAsync($"/api/covers/{id}", content, TestContext.Current.CancellationToken))
                {
                    Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
                }
            }
        }

        Assert.Null(await FindStoredAsync(id));
    }

    /// <summary>
    /// Creates the body of an upload
    /// </summary>
    /// <param name="data">Content of the image</param>
    /// <returns>The body</returns>
    private static ByteArrayContent CreateContent(byte[] data)
    {
        var content = new ByteArrayContent(data);

        content.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");

        return content;
    }

    /// <summary>
    /// Creates an upload request
    /// </summary>
    /// <param name="id">Identifier of the cover</param>
    /// <param name="data">Content of the image</param>
    /// <returns>The request</returns>
    private static HttpRequestMessage CreateUpload(Guid id, byte[] data)
    {
        var request = TsundokuApplicationFactory.CreateApiRequest(HttpMethod.Put, $"/api/covers/{id}");

        request.Content = CreateContent(data);

        return request;
    }

    /// <summary>
    /// Uploads a cover
    /// </summary>
    /// <param name="client">Client</param>
    /// <param name="id">Identifier of the cover</param>
    /// <param name="data">Content of the image</param>
    /// <returns>The status code of the response</returns>
    private static async Task<HttpStatusCode> UploadAsync(HttpClient client, Guid id, byte[] data)
    {
        using (var request = CreateUpload(id, data))
        {
            using (var response = await client.SendAsync(request, TestContext.Current.CancellationToken))
            {
                return response.StatusCode;
            }
        }
    }

    /// <summary>
    /// Creates a client that behaves like <see cref="TsundokuApplicationFactory.CreateBrowserClient"/>
    /// </summary>
    /// <returns>The client</returns>
    private HttpClient CreateClient()
    {
        return Factory.CreateClient(new WebApplicationFactoryClientOptions
                                    {
                                        AllowAutoRedirect = false,
                                        BaseAddress = new Uri("https://localhost"),
                                        HandleCookies = true
                                    });
    }

    /// <summary>
    /// Creates a client of a signed-in user
    /// </summary>
    /// <returns>The client</returns>
    private async Task<HttpClient> CreateSignedInClientAsync()
    {
        var client = CreateClient();

        await BrowserSignIn.SignInAsync(client, _provider, "user-1", "User 1");

        return client;
    }

    /// <summary>
    /// Downloads and stores a cover
    /// </summary>
    /// <param name="data">Content of the image</param>
    /// <returns>The identifier of the cover</returns>
    private async Task<Guid> AddFromUrlAsync(byte[] data)
    {
        _server.Respond(CoverUrl, "image/png", data);

        await using (var scope = Factory.Services.CreateAsyncScope())
        {
            var image = await scope.ServiceProvider
                                   .GetRequiredService<CoverImageService>()
                                   .AddFromUrlAsync(new Uri(CoverUrl), TestContext.Current.CancellationToken);

            await scope.ServiceProvider
                       .GetRequiredService<TsundokuDbContext>()
                       .SaveChangesAsync(TestContext.Current.CancellationToken);

            return image.Id;
        }
    }

    /// <summary>
    /// Deletes a cover
    /// </summary>
    /// <param name="id">Identifier of the cover</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task DeleteAsync(Guid id)
    {
        await using (var scope = Factory.Services.CreateAsyncScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<TsundokuDbContext>();

            context.CoverImages.Remove(await context.CoverImages.SingleAsync(image => image.Id == id, TestContext.Current.CancellationToken));

            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        }
    }

    /// <summary>
    /// Finds a stored cover, including a deleted one
    /// </summary>
    /// <param name="id">Identifier of the cover</param>
    /// <returns>The cover, or <see langword="null"/> if it is not stored</returns>
    private async Task<CoverImage?> FindStoredAsync(Guid id)
    {
        await using (var scope = Factory.Services.CreateAsyncScope())
        {
            return await scope.ServiceProvider
                              .GetRequiredService<TsundokuDbContext>()
                              .CoverImages
                              .IgnoreQueryFilters([TsundokuDbContext.SoftDeleteFilter])
                              .SingleOrDefaultAsync(image => image.Id == id, TestContext.Current.CancellationToken);
        }
    }

    /// <summary>
    /// Counts the stored covers, including deleted ones
    /// </summary>
    /// <returns>The number of covers</returns>
    private async Task<int> CountStoredAsync()
    {
        await using (var scope = Factory.Services.CreateAsyncScope())
        {
            return await scope.ServiceProvider
                              .GetRequiredService<TsundokuDbContext>()
                              .CoverImages
                              .IgnoreQueryFilters([TsundokuDbContext.SoftDeleteFilter])
                              .CountAsync(TestContext.Current.CancellationToken);
        }
    }

    #endregion // Methods

    #region IAsyncLifetime

    /// <inheritdoc/>
    public async ValueTask InitializeAsync()
    {
        _connectionString = await _database.CreateDatabaseAsync();
        _baseFactory = new TsundokuApplicationFactory(_connectionString, _provider.CreateSettings());
        _factory = _baseFactory.WithWebHostBuilder(builder => builder.ConfigureTestServices(_server.ConfigureClient));
    }

    #endregion // IAsyncLifetime

    #region IAsyncDisposable

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        if (_factory != null)
        {
            await _factory.DisposeAsync();
        }

        if (_baseFactory != null)
        {
            await _baseFactory.DisposeAsync();
        }

        _provider.Dispose();
        _server.Dispose();
    }

    #endregion // IAsyncDisposable
}