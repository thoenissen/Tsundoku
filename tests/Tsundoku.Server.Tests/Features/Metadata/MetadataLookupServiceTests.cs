using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

using Tsundoku.Data;
using Tsundoku.Data.Entities;
using Tsundoku.Server.Features.Metadata;
using Tsundoku.Server.Infrastructure.Database;
using Tsundoku.Server.Tests.Infrastructure;
using Tsundoku.Shared.Features.Metadata;

namespace Tsundoku.Server.Tests.Features.Metadata;

/// <summary>
/// Tests the cache of the metadata lookup
/// </summary>
[Trait("Category", "Integration")]
public sealed class MetadataLookupServiceTests : IClassFixture<PostgreSqlFixture>, IAsyncLifetime
{
    #region Constants

    /// <summary>
    /// Recorded ISBN
    /// </summary>
    private const string Isbn = "9783753945811";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Fixture providing the database
    /// </summary>
    private readonly PostgreSqlFixture _database;

    /// <summary>
    /// Stubbed sources
    /// </summary>
    private readonly FakeMetadataServer _server = new();

    /// <summary>
    /// Clock of the cache
    /// </summary>
    private readonly FakeTimeProvider _timeProvider = new(new DateTimeOffset(2027, 1, 1, 12, 0, 0, TimeSpan.Zero));

    /// <summary>
    /// Services of the application
    /// </summary>
    private ServiceProvider? _services;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="MetadataLookupServiceTests"/> class
    /// </summary>
    /// <param name="database">Fixture providing the database</param>
    public MetadataLookupServiceTests(PostgreSqlFixture database)
    {
        _database = database;
    }

    #endregion // Constructor

    #region Properties

    /// <summary>
    /// Services of the application
    /// </summary>
    private ServiceProvider Services => _services ?? throw new InvalidOperationException("The test is not initialized.");

    #endregion // Properties

    #region Methods

    /// <summary>
    /// A result is used for 30 days without asking a source again
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task ResultIsCachedForThirtyDays()
    {
        _server.RespondRecording(MetadataSource.Dnb, $"dnb-{Isbn}.xml");

        var first = await FindAsync();

        _timeProvider.Advance(TimeSpan.FromDays(30) - TimeSpan.FromSeconds(1));

        var second = await FindAsync();

        Assert.Single(_server.GetRequests(MetadataSource.Dnb));
        Assert.Equivalent(first, second, true);
        Assert.Equal(("Frieren - nach dem Ende der Reise", 15m, 2026), (second.Metadata?.SeriesTitle, second.Metadata?.VolumeNumber, second.Metadata?.ReleaseDate?.Year));

        _timeProvider.Advance(TimeSpan.FromSeconds(1));

        await FindAsync();

        Assert.Equal(2, _server.GetRequests(MetadataSource.Dnb).Count);
    }

    /// <summary>
    /// The result of a later source is not cached if an earlier one has failed, so the better source is asked again as soon as it is available
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task ResultAfterFailureIsNotCached()
    {
        _server.Respond(MetadataSource.Dnb, 429, string.Empty);
        _server.RespondRecording(MetadataSource.OpenLibrary, "open-library-9781974700523.json");

        Assert.Equal(MetadataSource.OpenLibrary, (await FindAsync()).Metadata?.Source);
        Assert.Empty(await GetEntriesAsync());

        _server.RespondRecording(MetadataSource.Dnb, $"dnb-{Isbn}.xml");

        Assert.Equal(MetadataSource.Dnb, (await FindAsync()).Metadata?.Source);
    }

    /// <summary>
    /// A result without a cover is not cached if a source failed while the cover was searched, so the next lookup can complete it
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task ResultWithoutCoverAfterFailureIsNotCached()
    {
        _server.RespondRecording(MetadataSource.Dnb, $"dnb-{Isbn}.xml");
        _server.Respond(MetadataSource.OpenLibrary, 503, string.Empty);

        var withoutCover = (await FindAsync()).Metadata;

        Assert.NotNull(withoutCover);
        Assert.Null(withoutCover.CoverImageUrl);
        Assert.Empty(await GetEntriesAsync());

        _server.Respond(MetadataSource.OpenLibrary, 200, """{ "title": "Another title", "covers": [1] }""");

        var withCover = (await FindAsync()).Metadata;

        Assert.Equal(withoutCover with
                                  {
                                      CoverImageUrl = $"https://covers.openlibrary.org/b/isbn/{Isbn}-L.jpg"
                                  },
                     withCover);
        Assert.Single(await GetEntriesAsync());
        Assert.Equal(withCover, (await FindAsync()).Metadata);
        Assert.Equal(2, _server.GetRequests(MetadataSource.Dnb).Count);
    }

    /// <summary>
    /// A result with the small cover of Google Books is not cached if Open Library has failed, so the next lookup can find the larger cover
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task SmallCoverAfterFailureIsNotCached()
    {
        _server.RespondRecording(MetadataSource.Dnb, $"dnb-{Isbn}.xml");
        _server.Respond(MetadataSource.GoogleBooks, 200, FakeMetadataServer.GoogleBooksHandwrittenAnswer.Replace("9781974700523", Isbn, StringComparison.Ordinal));
        _server.Respond(MetadataSource.OpenLibrary, 503, string.Empty);

        Assert.Equal("https://books.google.com/books/content?id=abc&zoom=1", (await FindAsync()).Metadata?.CoverImageUrl);
        Assert.Empty(await GetEntriesAsync());

        _server.Respond(MetadataSource.OpenLibrary, 200, """{ "title": "Another title", "covers": [1] }""");

        Assert.Equal($"https://covers.openlibrary.org/b/isbn/{Isbn}-L.jpg", (await FindAsync()).Metadata?.CoverImageUrl);
        Assert.Single(await GetEntriesAsync());
    }

    /// <summary>
    /// A cached result still contains the smaller cover, which replaces the larger one if that cannot be downloaded
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task SmallerCoverIsCached()
    {
        _server.RespondRecording(MetadataSource.Dnb, $"dnb-{Isbn}.xml");
        _server.Respond(MetadataSource.GoogleBooks, 200, FakeMetadataServer.GoogleBooksHandwrittenAnswer.Replace("9781974700523", Isbn, StringComparison.Ordinal));
        _server.Respond(MetadataSource.OpenLibrary, 200, """{ "title": "Another title", "covers": [1] }""");

        var found = (await FindAsync()).Metadata;
        var cached = (await FindAsync()).Metadata;

        Assert.Equal(($"https://covers.openlibrary.org/b/isbn/{Isbn}-L.jpg", "https://books.google.com/books/content?id=abc&zoom=1"), (cached?.CoverImageUrl, cached?.FallbackCoverImageUrl));
        Assert.Equal(found, cached);
        Assert.Single(_server.GetRequests(MetadataSource.Dnb));
    }

    /// <summary>
    /// A lookup without a result is not cached, because the sources add announced volumes at any time
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task MissingResultIsNotCached()
    {
        Assert.Null((await FindAsync()).Metadata);

        _server.RespondRecording(MetadataSource.Dnb, $"dnb-{Isbn}.xml");

        Assert.NotNull((await FindAsync()).Metadata);
    }

    /// <summary>
    /// Content that can no longer be read, for example a complete result stored before the response contained the smaller cover, is replaced
    /// </summary>
    /// <param name="content">Stored content</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData("no JSON")]
    [InlineData("{}")]
    [InlineData($$"""{ "isbn": "{{Isbn}}", "source": "Dnb", "title": "Title", "seriesTitle": null, "volumeNumber": 1, "publisher": null, "releaseDate": null, "coverImageUrl": null }""")]
    public async Task UnreadableContentIsReplaced(string content)
    {
        _server.RespondRecording(MetadataSource.Dnb, $"dnb-{Isbn}.xml");

        await AddEntryAsync(Isbn, content, TimeSpan.FromDays(1));

        Assert.Equal(15, (await FindAsync()).Metadata?.VolumeNumber);
        Assert.Equal(15, (await FindAsync()).Metadata?.VolumeNumber);
        Assert.Single(_server.GetRequests(MetadataSource.Dnb));
    }

    /// <summary>
    /// Storing a result deletes the expired entries of other ISBNs and keeps the others
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task ExpiredEntriesAreDeleted()
    {
        _server.RespondRecording(MetadataSource.Dnb, $"dnb-{Isbn}.xml");

        await AddEntryAsync("9783551756367", "{}", TimeSpan.Zero);
        await AddEntryAsync("9783964332295", "{}", TimeSpan.FromSeconds(1));

        await FindAsync();

        Assert.Equal([Isbn, "9783964332295"], (await GetEntriesAsync()).Select(entry => entry.Isbn));
    }

    /// <summary>
    /// Two simultaneous lookups of the same ISBN both succeed
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task SimultaneousLookupsSucceed()
    {
        _server.RespondRecording(MetadataSource.Dnb, $"dnb-{Isbn}.xml");

        var results = await Task.WhenAll(FindAsync(), FindAsync());

        Assert.All(results, result => Assert.Equal(15, result.Metadata?.VolumeNumber));
        Assert.Single(await GetEntriesAsync());
    }

    /// <summary>
    /// Looks up <see cref="Isbn"/> in a scope of its own, like a request
    /// </summary>
    /// <returns>The result</returns>
    private async Task<MetadataLookupResult> FindAsync()
    {
        await using (var scope = Services.CreateAsyncScope())
        {
            return await scope.ServiceProvider
                              .GetRequiredService<MetadataLookupService>()
                              .FindAsync(Isbn, TestContext.Current.CancellationToken);
        }
    }

    /// <summary>
    /// Adds an entry to the cache
    /// </summary>
    /// <param name="isbn">ISBN</param>
    /// <param name="content">Content</param>
    /// <param name="lifetime">Time until the entry expires</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task AddEntryAsync(string isbn, string content, TimeSpan lifetime)
    {
        await using (var scope = Services.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<TsundokuDbContext>();

            dbContext.MetadataCacheEntries.Add(new MetadataCacheEntry
                                               {
                                                   Isbn = isbn,
                                                   Content = content,
                                                   ExpiresAt = _timeProvider.GetUtcNow() + lifetime
                                               });

            await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
        }
    }

    /// <summary>
    /// Gets the entries of the cache
    /// </summary>
    /// <returns>The entries ordered by ISBN</returns>
    private async Task<IReadOnlyList<MetadataCacheEntry>> GetEntriesAsync()
    {
        await using (var scope = Services.CreateAsyncScope())
        {
            return await scope.ServiceProvider
                              .GetRequiredService<TsundokuDbContext>()
                              .MetadataCacheEntries
                              .AsNoTracking()
                              .OrderBy(entry => entry.Isbn)
                              .ToListAsync(TestContext.Current.CancellationToken);
        }
    }

    #endregion // Methods

    #region IAsyncLifetime

    /// <inheritdoc/>
    public async ValueTask InitializeAsync()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection([new($"ConnectionStrings:{DatabaseServiceCollectionExtensions.ConnectionStringName}", await _database.CreateDatabaseAsync())])
                                                      .Build();
        var services = new ServiceCollection();

        services.AddSingleton<IConfiguration>(configuration);
        services.AddSingleton<TimeProvider>(_timeProvider);
        services.AddLogging();
        services.AddTsundokuDatabase();
        services.AddTsundokuMetadata();
        _server.ConfigureClients(services);

        _services = services.BuildServiceProvider();

        await using (var scope = _services.CreateAsyncScope())
        {
            await scope.ServiceProvider
                       .GetRequiredService<TsundokuDbContext>()
                       .Database
                       .MigrateAsync(TestContext.Current.CancellationToken);
        }
    }

    #endregion // IAsyncLifetime

    #region IAsyncDisposable

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        if (_services != null)
        {
            await _services.DisposeAsync();
        }

        _server.Dispose();
    }

    #endregion // IAsyncDisposable
}