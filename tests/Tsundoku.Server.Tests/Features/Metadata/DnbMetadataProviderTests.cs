using System.Text;
using System.Xml;

using Tsundoku.Server.Features.Metadata.Dnb;
using Tsundoku.Shared.Features.Metadata;

namespace Tsundoku.Server.Tests.Features.Metadata;

/// <summary>
/// Tests the provider of the DNB, mostly with recorded answers
/// </summary>
public sealed class DnbMetadataProviderTests : MetadataProviderTestBase
{
    #region Constants

    /// <summary>
    /// ISBN of the records written by hand
    /// </summary>
    private const string Isbn = "9783000000003";

    #endregion // Constants

    #region Methods

    /// <summary>
    /// Series and number of a German manga are read from the field of the series, the field of the title or the title itself
    /// </summary>
    /// <param name="isbn">Recorded ISBN</param>
    /// <param name="title">Expected title</param>
    /// <param name="series">Expected title of the series</param>
    /// <param name="number">Expected number</param>
    /// <param name="publisher">Expected publisher</param>
    /// <param name="year">Expected year of the release; a reprint does not replace the one of the original</param>
    /// <param name="month">Expected month of the release</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData("9783551756367", "Abenteuer auf der Insel Gottes", "One piece", 26, "Carlsen Manga!", 2003, null)]
    [InlineData("9783753945811", "Frieren - nach dem Ende der Reise", "Frieren - nach dem Ende der Reise", 15, "Altraverse GmbH", 2026, null)]
    [InlineData("9783755508809", "Chainsaw Man 24", "Chainsaw Man", 24, "Egmont Manga", 2027, 4)]
    [InlineData("9783964332295", "Der brutal rebellierende Krieger", "Ex-Arm", 4, "Manga Cult", 2019, null)]
    public async Task SeriesAndNumberAreRead(string isbn, string title, string series, int number, string publisher, int year, int? month)
    {
        var metadata = await FindRecordingAsync(isbn);

        Assert.NotNull(metadata);
        Assert.Equal((isbn, MetadataSource.Dnb), (metadata.Isbn, metadata.Source));
        Assert.Equal((title, series, number), (metadata.Title, metadata.SeriesTitle, metadata.VolumeNumber));
        Assert.Equal(publisher, metadata.Publisher);
        Assert.Equal(new MetadataReleaseDate
                     {
                         Year = year,
                         Month = month
                     },
                     metadata.ReleaseDate);
        Assert.Null(metadata.CoverImageUrl);
    }

    /// <summary>
    /// A box is not mistaken for one of its volumes
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task BoxHasNoNumber()
    {
        var metadata = await FindRecordingAsync("9783755508793");

        Assert.NotNull(metadata);
        Assert.Equal("Chainsaw Man Schuber mit Band 12-24", metadata.Title);
        Assert.Null(metadata.SeriesTitle);
        Assert.Null(metadata.VolumeNumber);
    }

    /// <summary>
    /// An ISBN contained in the records of several volumes only returns what applies to all of them
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task IsbnOfSeveralVolumesHasNoNumberAndDate()
    {
        var metadata = await FindRecordingAsync("9783842007925");

        Assert.NotNull(metadata);
        Assert.Equal(("Blood lad", "Blood lad"), (metadata.Title, metadata.SeriesTitle));
        Assert.Null(metadata.VolumeNumber);
        Assert.Null(metadata.ReleaseDate);
        Assert.Equal("Tokyopop", metadata.Publisher);
    }

    /// <summary>
    /// If the volumes of a set have different publishers, none is returned
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task SetWithDifferentPublishersHasNone()
    {
        Server.Respond(MetadataSource.Dnb,
                       200,
                       CreateAnswer($"{CreateField("245", ("a", "Series"), ("n", "1"))}{CreateField("264", ("b", "Publisher 1"))}",
                                    $"{CreateField("245", ("a", "Series"), ("n", "2"))}{CreateField("264", ("b", "Publisher 2"))}"));

        var metadata = await FindAsync(Isbn);

        Assert.NotNull(metadata);
        Assert.Equal("Series", metadata.SeriesTitle);
        Assert.Null(metadata.VolumeNumber);
        Assert.Null(metadata.Publisher);
    }

    /// <summary>
    /// Records in which the ISBN is marked as wrong are ignored
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task RecordsWithCancelledIsbnAreIgnored()
    {
        var metadata = await FindRecordingAsync("9783000000003");

        Assert.Equal("Onboarding im öffentlichen Dienst", metadata?.Title);
        Assert.Null(metadata?.SeriesTitle);
    }

    /// <summary>
    /// An answer without records is no result
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task UnknownIsbnIsNoResult()
    {
        Assert.Null(await FindRecordingAsync("9781974700523"));

        var request = Assert.Single(Server.GetRequests(MetadataSource.Dnb));

        Assert.Equal("/sru/dnb", request.Path);
        Assert.Equal("?version=1.1&operation=searchRetrieve&query=num%3D9781974700523&recordSchema=MARC21-xml", new Uri(request.Url).Query);
    }

    /// <summary>
    /// Without a number in field 490, series and number are read from the fields 800 and 830
    /// </summary>
    /// <param name="tag">Field with the number</param>
    /// <param name="titleCode">Subfield with the title</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData("800", "t")]
    [InlineData("830", "a")]
    public async Task AddedSeriesFieldIsUsed(string tag, string titleCode)
    {
        Server.Respond(MetadataSource.Dnb,
                       200,
                       CreateAnswer($"{CreateField("245", ("a", "Title"))}{CreateField("490", ("a", "Action"))}{CreateField(tag, (titleCode, "Series"), ("v", "Band 7"))}"));

        var metadata = await FindAsync(Isbn);

        Assert.Equal(("Title", "Series", 7m), (metadata?.Title, metadata?.SeriesTitle, metadata?.VolumeNumber));
    }

    /// <summary>
    /// Records without field 264 have the publication in field 260
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task OlderPublicationFieldIsUsed()
    {
        Server.Respond(MetadataSource.Dnb,
                       200,
                       CreateAnswer($"{CreateField("245", ("a", "Title"))}{CreateField("260", ' ', ("b", "Publisher"), ("c", "2003"))}"));

        var metadata = await FindAsync(Isbn);

        Assert.Equal("Publisher", metadata?.Publisher);
        Assert.Equal(new MetadataReleaseDate
                     {
                         Year = 2003
                     },
                     metadata?.ReleaseDate);
    }

    /// <summary>
    /// Only a field 264 with the second indicator for a publication is used, not for example the one of the copyright
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task OtherPublicationStatementIsIgnored()
    {
        Server.Respond(MetadataSource.Dnb,
                       200,
                       CreateAnswer($"{CreateField("245", ("a", "Title"))}{CreateField("264", '4', ("b", "Owner"), ("c", "2019"))}{CreateField("264", ("b", "Publisher"), ("c", "2020"))}"));

        var metadata = await FindAsync(Isbn);

        Assert.Equal("Publisher", metadata?.Publisher);
        Assert.Equal(new MetadataReleaseDate
                     {
                         Year = 2020
                     },
                     metadata?.ReleaseDate);
    }

    /// <summary>
    /// The announced month is not used if the volume was published in another year
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task AnnouncedMonthOfOtherYearIsIgnored()
    {
        Server.Respond(MetadataSource.Dnb,
                       200,
                       CreateAnswer($"{CreateField("245", ("a", "Title"))}{CreateField("263", ("a", "201911"))}{CreateField("264", ("b", "Publisher"), ("c", "2020"))}"));

        var metadata = await FindAsync(Isbn);

        Assert.Equal("Publisher", metadata?.Publisher);
        Assert.Equal(new MetadataReleaseDate
                     {
                         Year = 2020
                     },
                     metadata?.ReleaseDate);
    }

    /// <summary>
    /// The texts are composed, freed of the marks around an article, and cut before a statement of responsibility
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task TextsAreCleaned()
    {
        Server.Respond(MetadataSource.Dnb,
                       200,
                       CreateAnswer($"{CreateField("245", ("a", "\u0098Die\u009C Bu\u0308cher / Name"), ("n", "3"))}{CreateField("264", ("b", " Mu\u0308ller "), ("c", "2020"))}"));

        var metadata = await FindAsync(Isbn);

        Assert.Equal(("Die B\u00FCcher", "Die B\u00FCcher", "M\u00FCller"), (metadata?.Title, metadata?.SeriesTitle, metadata?.Publisher));
    }

    /// <summary>
    /// A record without a title is no result
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task RecordWithoutTitleIsNoResult()
    {
        Server.Respond(MetadataSource.Dnb, 200, CreateAnswer(CreateField("490", ("a", "Series"), ("v", "1"))));

        Assert.Null(await FindAsync(Isbn));
    }

    /// <summary>
    /// The DNB reports an error with the status code 200, which must not look like an unknown ISBN
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task DiagnosticsAreFailure()
    {
        Server.RespondRecording(MetadataSource.Dnb, "dnb-diagnostics.xml");

        await Assert.ThrowsAsync<InvalidDataException>(() => FindAsync(Isbn));
    }

    /// <summary>
    /// A document type definition is rejected, because it could make the server load other resources
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task DocumentTypeDefinitionIsFailure()
    {
        Server.Respond(MetadataSource.Dnb, 200, $"<!DOCTYPE x [<!ENTITY a \"b\">]>{CreateAnswer(CreateField("245", ("a", "&a;")))}");

        await Assert.ThrowsAsync<XmlException>(() => FindAsync(Isbn));
    }

    /// <summary>
    /// Creates an answer with records that belong to <see cref="Isbn"/>
    /// </summary>
    /// <param name="records">Fields of the records</param>
    /// <returns>The body of the response</returns>
    private static string CreateAnswer(params string[] records)
    {
        var answer = new StringBuilder("<searchRetrieveResponse xmlns=\"http://www.loc.gov/zing/srw/\"><records>");

        foreach (var fields in records)
        {
            answer.Append("<record><recordData><record xmlns=\"http://www.loc.gov/MARC21/slim\">")
                  .Append(CreateField("020", ("a", "978-3-00-000000-3")))
                  .Append(fields)
                  .Append("</record></recordData></record>");
        }

        return answer.Append("</records></searchRetrieveResponse>")
                     .ToString();
    }

    /// <summary>
    /// Creates a field of a record with the second indicator <c>1</c>, which marks a publication in field 264
    /// </summary>
    /// <param name="tag">Tag</param>
    /// <param name="subfields">Codes and texts of the subfields</param>
    /// <returns>The XML element</returns>
    private static string CreateField(string tag, params (string Code, string Text)[] subfields)
    {
        return CreateField(tag, '1', subfields);
    }

    /// <summary>
    /// Creates a field of a record
    /// </summary>
    /// <param name="tag">Tag</param>
    /// <param name="secondIndicator">Second indicator</param>
    /// <param name="subfields">Codes and texts of the subfields</param>
    /// <returns>The XML element</returns>
    private static string CreateField(string tag, char secondIndicator, params (string Code, string Text)[] subfields)
    {
        return $"<datafield tag=\"{tag}\" ind1=\" \" ind2=\"{secondIndicator}\">{string.Concat(subfields.Select(subfield => $"<subfield code=\"{subfield.Code}\">{subfield.Text}</subfield>"))}</datafield>";
    }

    /// <summary>
    /// Looks up a recorded ISBN
    /// </summary>
    /// <param name="isbn">ISBN</param>
    /// <returns>The metadata</returns>
    private Task<IsbnMetadataResponse?> FindRecordingAsync(string isbn)
    {
        Server.RespondRecording(MetadataSource.Dnb, $"dnb-{isbn}.xml");

        return FindAsync(isbn);
    }

    /// <summary>
    /// Looks up an ISBN
    /// </summary>
    /// <param name="isbn">ISBN</param>
    /// <returns>The metadata</returns>
    private Task<IsbnMetadataResponse?> FindAsync(string isbn)
    {
        return CreateService<DnbMetadataProvider>().FindAsync(isbn, TestContext.Current.CancellationToken);
    }

    #endregion // Methods
}