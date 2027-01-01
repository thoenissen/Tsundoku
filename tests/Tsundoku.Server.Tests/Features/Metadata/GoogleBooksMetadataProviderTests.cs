using System.Net;
using System.Text;

using Tsundoku.Server.Features.Metadata.GoogleBooks;
using Tsundoku.Shared.Features.Metadata;

namespace Tsundoku.Server.Tests.Features.Metadata;

/// <summary>
/// Tests the provider of Google Books
/// </summary>
public sealed class GoogleBooksMetadataProviderTests : MetadataProviderTestBase
{
    #region Constants

    /// <summary>
    /// ISBN of <see cref="FakeMetadataServer.GoogleBooksHandwrittenAnswer"/>
    /// </summary>
    private const string Isbn = "9781974700523";

    #endregion // Constants

    #region Methods

    /// <summary>
    /// The book with the requested ISBN is mapped, and its cover uses HTTPS
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task BookIsMapped()
    {
        Server.Respond(MetadataSource.GoogleBooks, 200, FakeMetadataServer.GoogleBooksHandwrittenAnswer);

        var metadata = await FindAsync(ApiKey);

        Assert.NotNull(metadata);
        Assert.Equal((Isbn, MetadataSource.GoogleBooks), (metadata.Isbn, metadata.Source));
        Assert.Equal(("Demon Slayer, Vol. 1", "Demon Slayer", 1m), (metadata.Title, metadata.SeriesTitle, metadata.VolumeNumber));
        Assert.Equal("VIZ Media LLC", metadata.Publisher);
        Assert.Equal(new MetadataReleaseDate
                     {
                         Year = 2018,
                         Month = 7,
                         Day = 3
                     },
                     metadata.ReleaseDate);
        Assert.Equal("https://books.google.com/books/content?id=abc&zoom=1", metadata.CoverImageUrl);
    }

    /// <summary>
    /// No match, a book with another ISBN and a book without a title are no result
    /// </summary>
    /// <param name="body">Body of the response</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(FakeMetadataServer.GoogleBooksEmptyAnswer)]
    [InlineData("""{ "items": [{ "volumeInfo": { "title": "Title", "industryIdentifiers": [{ "type": "ISBN_13", "identifier": "9781421582696" }] } }] }""")]
    [InlineData("""{ "items": [{ "volumeInfo": { "title": "Title" } }] }""")]
    [InlineData("""{ "items": [{ "volumeInfo": { "industryIdentifiers": [{ "type": "ISBN_13", "identifier": "9781974700523" }] } }] }""")]
    public async Task AnswerWithoutMatchingBookIsNoResult(string body)
    {
        Server.Respond(MetadataSource.GoogleBooks, 200, body);

        Assert.Null(await FindAsync(ApiKey));
    }

    /// <summary>
    /// The API key is sent as a header and not as part of the address
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task ApiKeyIsSentAsHeader()
    {
        await FindAsync(ApiKey);

        var request = Assert.Single(Server.GetRequests(MetadataSource.GoogleBooks));

        Assert.Equal("/books/v1/volumes", request.Path);
        Assert.Equal($"?q=isbn:{Isbn}", Uri.UnescapeDataString(new Uri(request.Url).Query));
        Assert.Equal(ApiKey, Assert.Single(Assert.Single(request.Headers ?? throw new InvalidOperationException("The request has no headers."), header => string.Equals(header.Key, GoogleBooksMetadataProvider.ApiKeyHeader, StringComparison.OrdinalIgnoreCase)).Value));
    }

    /// <summary>
    /// Without an API key Google rejects every request, which is the normal state and not a failure
    /// </summary>
    /// <param name="apiKey">Missing API key</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public async Task RejectedRequestWithoutKeyIsNoResult(string? apiKey)
    {
        RespondRejected();

        Assert.Null(await FindAsync(apiKey));

        var request = Assert.Single(Server.GetRequests(MetadataSource.GoogleBooks));

        Assert.DoesNotContain(request.Headers?.Keys ?? [], name => string.Equals(name, GoogleBooksMetadataProvider.ApiKeyHeader, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// With an API key a rejected request is a failure
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task RejectedRequestWithKeyIsFailure()
    {
        RespondRejected();

        var exception = await Assert.ThrowsAsync<HttpRequestException>(() => FindAsync(ApiKey));

        Assert.Equal(HttpStatusCode.TooManyRequests, exception.StatusCode);
    }

    /// <summary>
    /// An invalid API key is a failure
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task InvalidKeyIsFailure()
    {
        Server.Respond(MetadataSource.GoogleBooks, 400, """{ "error": { "code": 400, "message": "API key not valid. Please pass a valid API key." } }""");

        await Assert.ThrowsAsync<HttpRequestException>(() => FindAsync(ApiKey));
    }

    /// <summary>
    /// Lets Google Books answer with the recorded rejection of a request without an API key
    /// </summary>
    private void RespondRejected()
    {
        Server.Respond(MetadataSource.GoogleBooks, 429, Encoding.UTF8.GetString(FakeMetadataServer.ReadRecording("google-books-rejected-without-key.json")));
    }

    /// <summary>
    /// Looks up <see cref="Isbn"/>
    /// </summary>
    /// <param name="apiKey">API key</param>
    /// <returns>The metadata</returns>
    private Task<IsbnMetadataResponse?> FindAsync(string? apiKey)
    {
        return CreateService<GoogleBooksMetadataProvider>(apiKey).FindAsync(Isbn, TestContext.Current.CancellationToken);
    }

    #endregion // Methods
}