using System.Net;
using System.Net.Sockets;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

using Tsundoku.Server.Features.Metadata;
using Tsundoku.Server.Features.Metadata.Dnb;
using Tsundoku.Server.Tests.Infrastructure.Logging;
using Tsundoku.Shared.Features.Metadata;

namespace Tsundoku.Server.Tests.Features.Metadata;

/// <summary>
/// Tests the order of the providers and the change to the next one
/// </summary>
public sealed class MetadataProviderChainTests : MetadataProviderTestBase
{
    #region Constants

    /// <summary>
    /// ISBN the stubbed sources can know
    /// </summary>
    private const string Isbn = "9781974700523";

    /// <summary>
    /// ISBN of a German volume the DNB and Open Library know
    /// </summary>
    private const string GermanIsbn = "9783551756367";

    /// <summary>
    /// Address of the cover at Open Library
    /// </summary>
    private const string OpenLibraryCoverUrl = $"https://covers.openlibrary.org/b/isbn/{GermanIsbn}-L.jpg";

    #endregion // Constants

    #region Methods

    /// <summary>
    /// The chain ends with the first result if it has a cover
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task LaterProvidersAreNotAsked()
    {
        Server.Respond(MetadataSource.GoogleBooks, 200, FakeMetadataServer.GoogleBooksHandwrittenAnswer);

        var result = await FindAsync();

        Assert.Equal(MetadataSource.GoogleBooks, result.Metadata?.Source);
        Assert.NotNull(result.Metadata?.CoverImageUrl);
        Assert.False(result.HasFailures);
        Assert.Empty(Server.GetRequests(MetadataSource.OpenLibrary));
    }

    /// <summary>
    /// A result without a cover gets the one of the next source that has one, and keeps all its other values
    /// </summary>
    /// <param name="source">First source with a cover</param>
    /// <param name="expectedUrl">Expected address of the cover</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(MetadataSource.OpenLibrary, OpenLibraryCoverUrl)]
    [InlineData(MetadataSource.GoogleBooks, "https://books.google.com/books/content?id=abc&zoom=1")]
    public async Task MissingCoverIsTakenFromLaterProvider(MetadataSource source, string expectedUrl)
    {
        Server.RespondRecording(MetadataSource.OpenLibrary, $"open-library-{GermanIsbn}.json");

        if (source == MetadataSource.GoogleBooks)
        {
            Server.Respond(MetadataSource.GoogleBooks, 200, FakeMetadataServer.GoogleBooksHandwrittenAnswer.Replace(Isbn, GermanIsbn, StringComparison.Ordinal));
        }

        var dnbResult = await FindGermanVolumeAtDnbAsync();
        var result = await FindGermanVolumeAsync();

        Assert.Equal(dnbResult with
                               {
                                   CoverImageUrl = expectedUrl
                               },
                     result.Metadata);
        Assert.False(result.HasFailures);
        Assert.Equal(source == MetadataSource.OpenLibrary ? 1 : 0, Server.GetRequests(MetadataSource.OpenLibrary).Count);
    }

    /// <summary>
    /// If no source has a cover, the first result is returned without one
    /// </summary>
    /// <param name="statusCode">Status code of Open Library</param>
    /// <param name="body">Body of Open Library</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(404, "")]
    [InlineData(200, """{ "title": "ONE PIECE 26" }""")]
    public async Task MissingCoverKeepsResult(int statusCode, string body)
    {
        Server.Respond(MetadataSource.OpenLibrary, statusCode, body);

        var dnbResult = await FindGermanVolumeAtDnbAsync();
        var result = await FindGermanVolumeAsync();

        Assert.Equal(dnbResult, result.Metadata);
        Assert.False(result.HasFailures);
        Assert.Single(Server.GetRequests(MetadataSource.GoogleBooks));
        Assert.Single(Server.GetRequests(MetadataSource.OpenLibrary));
    }

    /// <summary>
    /// A source that fails while the cover is searched does not affect the result; the failure is only reported if it can be the reason for the missing cover
    /// </summary>
    /// <param name="failingSource">Source that fails</param>
    /// <param name="expectedUrl">Expected address of the cover</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(MetadataSource.OpenLibrary, null)]
    [InlineData(MetadataSource.GoogleBooks, OpenLibraryCoverUrl)]
    public async Task FailureWhileLookingForCoverKeepsResult(MetadataSource failingSource, string? expectedUrl)
    {
        Server.RespondRecording(MetadataSource.OpenLibrary, $"open-library-{GermanIsbn}.json");
        Server.Respond(failingSource, 503, string.Empty);

        var dnbResult = await FindGermanVolumeAtDnbAsync();
        var result = await FindGermanVolumeAsync();

        Assert.Equal(dnbResult with
                               {
                                   CoverImageUrl = expectedUrl
                               },
                     result.Metadata);
        Assert.Equal(expectedUrl == null, result.HasFailures);
        Assert.Equal(failingSource, Assert.Single(GetWarnings()).Properties["Source"]);
    }

    /// <summary>
    /// A failure before the first result is still reported if a later source has the cover, because the failed source may know the book better
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task FailureBeforeResultIsReportedDespiteLaterCover()
    {
        const string answerWithoutCover = """
                                          {
                                            "items": [
                                              {
                                                "volumeInfo": {
                                                  "title": "Demon Slayer, Vol. 1",
                                                  "industryIdentifiers": [{ "type": "ISBN_13", "identifier": "9781974700523" }]
                                                }
                                              }
                                            ]
                                          }
                                          """;

        Server.Respond(MetadataSource.Dnb, 503, string.Empty);
        Server.Respond(MetadataSource.GoogleBooks, 200, answerWithoutCover);
        Server.RespondRecording(MetadataSource.OpenLibrary, $"open-library-{Isbn}.json");

        var result = await FindAsync();

        Assert.Equal(MetadataSource.GoogleBooks, result.Metadata?.Source);
        Assert.NotNull(result.Metadata?.CoverImageUrl);
        Assert.True(result.HasFailures);
    }

    /// <summary>
    /// If a provider does not know the ISBN, the next one is asked
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task ProviderWithoutResultIsSkipped()
    {
        Server.RespondRecording(MetadataSource.OpenLibrary, "open-library-9781974700523.json");

        var toOpenLibrary = await FindAsync();

        Server.Respond(MetadataSource.GoogleBooks, 200, FakeMetadataServer.GoogleBooksHandwrittenAnswer);

        var toGoogleBooks = await FindAsync();

        Assert.Equal((MetadataSource.OpenLibrary, false), (toOpenLibrary.Metadata?.Source, toOpenLibrary.HasFailures));
        Assert.Equal((MetadataSource.GoogleBooks, false), (toGoogleBooks.Metadata?.Source, toGoogleBooks.HasFailures));
        Assert.Single(Server.GetRequests(MetadataSource.OpenLibrary));
    }

    /// <summary>
    /// If a provider fails, the next one is asked, and the failure is logged with the name of the source
    /// </summary>
    /// <param name="statusCode">Status code of the DNB</param>
    /// <param name="body">Body of the DNB</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(500, "")]
    [InlineData(429, "<!DOCTYPE html><html><body>Too Many Requests</body></html>")]
    [InlineData(200, "<html><body>Maintenance")]
    [InlineData(200, """<searchRetrieveResponse xmlns="http://www.loc.gov/zing/srw/"><diagnostics>Unsupported index</diagnostics></searchRetrieveResponse>""")]
    public async Task FailingProviderIsSkipped(int statusCode, string body)
    {
        Server.Respond(MetadataSource.Dnb, statusCode, body);
        Server.Respond(MetadataSource.GoogleBooks, 200, FakeMetadataServer.GoogleBooksHandwrittenAnswer);

        var result = await FindAsync();

        Assert.Equal((MetadataSource.GoogleBooks, true), (result.Metadata?.Source, result.HasFailures));
        Assert.Equal(MetadataSource.Dnb, Assert.Single(GetWarnings()).Properties["Source"]);
        Assert.Single(Server.GetRequests(MetadataSource.Dnb));
    }

    /// <summary>
    /// If a provider cannot be reached, the next one is asked
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task UnreachableProviderIsSkipped()
    {
        Server.Respond(MetadataSource.GoogleBooks, 200, FakeMetadataServer.GoogleBooksHandwrittenAnswer);

        using (var listener = new TcpListener(IPAddress.Loopback, 0))
        {
            listener.Start();

            var address = new Uri($"http://{listener.LocalEndpoint}");

            listener.Stop();

            var result = await FindAsync(configure: services => services.AddHttpClient<DnbMetadataProvider>(client => client.BaseAddress = address));

            Assert.Equal((MetadataSource.GoogleBooks, true), (result.Metadata?.Source, result.HasFailures));
        }
    }

    /// <summary>
    /// If a provider does not answer in time, the next one is asked
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task SlowProviderIsSkipped()
    {
        Server.HoldResponse(MetadataSource.Dnb);
        Server.Respond(MetadataSource.GoogleBooks, 200, FakeMetadataServer.GoogleBooksHandwrittenAnswer);

        var result = await FindAsync(configure: services => services.AddHttpClient<DnbMetadataProvider>(client => client.Timeout = TimeSpan.FromMilliseconds(200)));

        Assert.Equal((MetadataSource.GoogleBooks, true), (result.Metadata?.Source, result.HasFailures));
    }

    /// <summary>
    /// A lookup without a result tells whether a provider has failed, so an outage does not look like an unknown ISBN
    /// </summary>
    /// <param name="statusCode">Status code of Open Library, the last provider</param>
    /// <param name="hasFailures">Whether a failure is expected</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(404, false)]
    [InlineData(503, true)]
    public async Task MissingResultReportsFailures(int statusCode, bool hasFailures)
    {
        Server.Respond(MetadataSource.OpenLibrary, statusCode, string.Empty);

        var result = await FindAsync();

        Assert.Null(result.Metadata);
        Assert.Equal(hasFailures, result.HasFailures);
        Assert.Single(Server.GetRequests(MetadataSource.Dnb));
        Assert.Single(Server.GetRequests(MetadataSource.GoogleBooks));
        Assert.Single(Server.GetRequests(MetadataSource.OpenLibrary));
    }

    /// <summary>
    /// If the caller cancels the lookup, no other provider is asked and no failure is logged
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task CancellationOfCallerIsPassedOn()
    {
        Server.HoldResponse(MetadataSource.Dnb);

        using (var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken))
        {
            var lookup = CreateService<MetadataProviderChain>().FindAsync(Isbn, cancellation.Token);

            await Server.WaitForRequestAsync();
            await cancellation.CancelAsync();

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => lookup);
        }

        Assert.Empty(Server.GetRequests(MetadataSource.GoogleBooks));
        Assert.Empty(GetWarnings());
    }

    /// <summary>
    /// The API key does not appear in a log entry of any level, also if Google Books fails
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task ApiKeyIsNotLogged()
    {
        Server.Respond(MetadataSource.GoogleBooks, 400, string.Empty);

        var result = await FindAsync(ApiKey);

        Assert.True(result.HasFailures);
        Assert.NotEmpty(Logs.Entries);
        Assert.All(Logs.Entries,
                   entry =>
                   {
                       Assert.DoesNotContain(ApiKey, entry.Message, StringComparison.Ordinal);
                       Assert.DoesNotContain(ApiKey, entry.Exception?.ToString() ?? string.Empty, StringComparison.Ordinal);
                   });
    }

    /// <summary>
    /// Gets the warnings of the chain
    /// </summary>
    /// <returns>The log entries</returns>
    private IEnumerable<CapturedLogEntry> GetWarnings()
    {
        return Logs.Entries.Where(entry => entry.Category == typeof(MetadataProviderChain).FullName && entry.Level == LogLevel.Warning);
    }

    /// <summary>
    /// Looks up <see cref="GermanIsbn"/>, which the DNB knows
    /// </summary>
    /// <returns>The result</returns>
    private Task<MetadataLookupResult> FindGermanVolumeAsync()
    {
        Server.RespondRecording(MetadataSource.Dnb, $"dnb-{GermanIsbn}.xml");

        return CreateService<MetadataProviderChain>().FindAsync(GermanIsbn, TestContext.Current.CancellationToken);
    }

    /// <summary>
    /// Looks up <see cref="GermanIsbn"/> at the DNB alone
    /// </summary>
    /// <returns>The metadata of the DNB</returns>
    private async Task<IsbnMetadataResponse> FindGermanVolumeAtDnbAsync()
    {
        Server.RespondRecording(MetadataSource.Dnb, $"dnb-{GermanIsbn}.xml");

        var metadata = await CreateService<DnbMetadataProvider>().FindAsync(GermanIsbn, TestContext.Current.CancellationToken);

        Assert.NotNull(metadata);
        Assert.Null(metadata.CoverImageUrl);

        return metadata;
    }

    /// <summary>
    /// Looks up <see cref="Isbn"/>
    /// </summary>
    /// <param name="apiKey">API key of Google Books</param>
    /// <param name="configure">Changes the registrations</param>
    /// <returns>The result</returns>
    private Task<MetadataLookupResult> FindAsync(string? apiKey = null, Action<IServiceCollection>? configure = null)
    {
        return CreateService<MetadataProviderChain>(apiKey, configure).FindAsync(Isbn, TestContext.Current.CancellationToken);
    }

    #endregion // Methods
}