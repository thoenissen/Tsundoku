using Tsundoku.Server.Features.Metadata.OpenLibrary;
using Tsundoku.Shared.Features.Metadata;

namespace Tsundoku.Server.Tests.Features.Metadata;

/// <summary>
/// Tests the provider of Open Library with recorded answers
/// </summary>
public sealed class OpenLibraryMetadataProviderTests : MetadataProviderTestBase
{
    #region Methods

    /// <summary>
    /// The edition behind the redirect is mapped with the address of its cover
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task EditionIsMapped()
    {
        var metadata = await FindRecordingAsync("9781421582696");

        Assert.NotNull(metadata);
        Assert.Equal(("9781421582696", MetadataSource.OpenLibrary), (metadata.Isbn, metadata.Source));
        Assert.Equal(("My Hero Academia, Vol. 1", "My Hero Academia", 1m), (metadata.Title, metadata.SeriesTitle, metadata.VolumeNumber));
        Assert.Equal("VIZ Media LLC", metadata.Publisher);
        Assert.Equal(new MetadataReleaseDate
                     {
                         Year = 2015,
                         Month = 8,
                         Day = 4
                     },
                     metadata.ReleaseDate);
        Assert.Equal("https://covers.openlibrary.org/b/isbn/9781421582696-L.jpg", metadata.CoverImageUrl);
        Assert.Equal("/isbn/9781421582696.json", Assert.Single(Server.GetRequests(MetadataSource.OpenLibrary)).Path);
    }

    /// <summary>
    /// The number is read from the subtitle, whose other text stays part of the series
    /// </summary>
    /// <param name="isbn">Recorded ISBN</param>
    /// <param name="title">Expected title</param>
    /// <param name="series">Expected title of the series</param>
    /// <param name="number">Expected number</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData("9781974700523", "Demon slayer", "Demon slayer: Kimetsu no yaiba", 1)]
    [InlineData("9781975360306", "Bungo Stray Dogs", "Bungo Stray Dogs: Beast", 4)]
    public async Task NumberInSubtitleIsRead(string isbn, string title, string series, int number)
    {
        var metadata = await FindRecordingAsync(isbn);

        Assert.Equal((title, series, number), (metadata?.Title, metadata?.SeriesTitle, metadata?.VolumeNumber));
    }

    /// <summary>
    /// No address is returned if the edition has no cover, because it would return an empty image
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task EditionWithoutCoverHasNoCoverUrl()
    {
        var metadata = await FindRecordingAsync("9781975360306");

        Assert.NotNull(metadata);
        Assert.Null(metadata.CoverImageUrl);
    }

    /// <summary>
    /// A deleted cover is not a cover
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task DeletedCoverHasNoCoverUrl()
    {
        Server.Respond(MetadataSource.OpenLibrary, 200, """{ "title": "Title", "covers": [-1, null] }""");

        var metadata = await FindAsync("9781974700523");

        Assert.NotNull(metadata);
        Assert.Null(metadata.CoverImageUrl);
    }

    /// <summary>
    /// An unknown ISBN and an edition without a title are no result
    /// </summary>
    /// <param name="statusCode">Status code of the response</param>
    /// <param name="body">Body of the response</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(404, "")]
    [InlineData(200, """{ "publishers": ["Publisher"] }""")]
    public async Task MissingEditionIsNoResult(int statusCode, string body)
    {
        Server.Respond(MetadataSource.OpenLibrary, statusCode, body);

        Assert.Null(await FindAsync("9781974700523"));
    }

    /// <summary>
    /// Looks up a recorded ISBN
    /// </summary>
    /// <param name="isbn">ISBN</param>
    /// <returns>The metadata</returns>
    private Task<IsbnMetadataResponse?> FindRecordingAsync(string isbn)
    {
        Server.RespondRecording(MetadataSource.OpenLibrary, $"open-library-{isbn}.json");

        return FindAsync(isbn);
    }

    /// <summary>
    /// Looks up an ISBN
    /// </summary>
    /// <param name="isbn">ISBN</param>
    /// <returns>The metadata</returns>
    private Task<IsbnMetadataResponse?> FindAsync(string isbn)
    {
        return CreateService<OpenLibraryMetadataProvider>().FindAsync(isbn, TestContext.Current.CancellationToken);
    }

    #endregion // Methods
}