using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

using Microsoft.Extensions.DependencyInjection;

using Tsundoku.Client.Features.Series;
using Tsundoku.Client.Features.Sync;
using Tsundoku.Client.Infrastructure.Connectivity;
using Tsundoku.Client.Tests.Features.Sync;
using Tsundoku.Client.Tests.Infrastructure;
using Tsundoku.Shared.Features.AniList;
using Tsundoku.Shared.Features.Series;
using Tsundoku.Shared.Features.Sync;
using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Client.Tests.Features.Series;

/// <summary>
/// Tests adding a series found on AniList with its first edition and volumes
/// </summary>
public sealed class AddSeriesPageTests : ClientTestContext
{
    #region Constants

    /// <summary>
    /// Path of the search
    /// </summary>
    private const string SearchPath = "/api/anilist/search";

    /// <summary>
    /// Path of the change feed
    /// </summary>
    private const string ChangesPath = "/api/sync/changes";

    /// <summary>
    /// Path of the commands
    /// </summary>
    private const string CommandsPath = "/api/sync/commands";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Collection stored on the server
    /// </summary>
    private readonly CollectionState _stored = new();

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="AddSeriesPageTests"/> class
    /// </summary>
    public AddSeriesPageTests()
    {
        StubSearch(AddSeriesTestData.CreateMedia());
        StubCover(HttpStatusCode.Created);
        StubCommands(_ => null);
        StubChanges();
    }

    #endregion // Constructor

    #region Properties

    /// <summary>
    /// Paths of the requests that stored a cover
    /// </summary>
    private IReadOnlyList<string> CoverRequests => Server.Requests
                                                         .Where(request => request.Method == HttpMethod.Put)
                                                         .Select(request => request.Path)
                                                         .ToList();

    /// <summary>
    /// Commands of every request that sent some
    /// </summary>
    private IReadOnlyList<IReadOnlyList<SyncCommand>> SentCommands => Server.Requests
                                                                            .Where(request => request.Path == CommandsPath)
                                                                            .Select(request => ReadCommands(request.Body))
                                                                            .ToList();

    #endregion // Properties

    #region Methods

    /// <summary>
    /// The results are shown with their cover, titles and format, and the search text reaches the server unchanged
    /// </summary>
    [Fact]
    public void SearchShowsResults()
    {
        string? query = null;

        Server.Respond(HttpMethod.Get,
                       SearchPath,
                       request =>
                       {
                           query = request.RequestUri?.Query;

                           return new HttpResponseMessage(HttpStatusCode.OK)
                                  {
                                      Content = JsonContent.Create(new[]
                                                                   {
                                                                       AddSeriesTestData.CreateMedia(),
                                                                       AddSeriesTestData.CreateMedia(null, " ", null, 2),
                                                                       new AniListMediaResponse
                                                                       {
                                                                           Id = 3,
                                                                           Type = SeriesType.Manga,
                                                                           Format = AniListMediaFormat.OneShot,
                                                                           TitleEnglish = "Only English"
                                                                       }
                                                                   })
                                  };
                       });

        var cut = Render<AddSeriesPage>();

        Search(cut, " a & b? ");

        var results = cut.WaitForElements(".search-results__item");

        Assert.Equal("?query=a%20%26%20b%3F", query);
        Assert.Equal(2, results.Count);
        Assert.Equal(["Romaji", "English", "Native", "Light novel"], results[0].QuerySelectorAll(".media-summary__text > span").Select(element => element.TextContent));
        Assert.Equal(AddSeriesTestData.CoverPath, results[0].QuerySelector("img")?.GetAttribute("src"));
        Assert.Equal(["Only English", "One-shot"], results[1].QuerySelectorAll(".media-summary__text > span").Select(element => element.TextContent));
        Assert.Null(results[1].QuerySelector("img"));
    }

    /// <summary>
    /// A blank text is not searched
    /// </summary>
    [Fact]
    public void BlankTextIsNotSearched()
    {
        var cut = Render<AddSeriesPage>();

        Search(cut, "  ");

        Assert.Empty(Server.Requests);
    }

    /// <summary>
    /// A search without results and every kind of failure have their own text
    /// </summary>
    /// <param name="statusCode">Status code of the answer, or <see langword="null"/> if the server does not answer</param>
    /// <param name="expected">Expected text</param>
    [Theory]
    [InlineData(HttpStatusCode.OK, "No series found.")]
    [InlineData(HttpStatusCode.BadGateway, "The search failed. Please try again.")]
    [InlineData(HttpStatusCode.ServiceUnavailable, "AniList is currently limiting requests. Please try again in a moment.")]
    [InlineData(null, "The search failed. Please try again.")]
    public void SearchProblemsAreShown(HttpStatusCode? statusCode, string expected)
    {
        Server.Respond(HttpMethod.Get,
                       SearchPath,
                       _ =>
                       {
                           var response = new HttpResponseMessage(statusCode ?? throw new HttpRequestException("The server cannot be reached."))
                                          {
                                              Content = JsonContent.Create(Array.Empty<AniListMediaResponse>())
                                          };

                           response.Headers.RetryAfter = new RetryConditionHeaderValue(TimeSpan.FromSeconds(30));

                           return response;
                       });

        var cut = Render<AddSeriesPage>();

        Search(cut, "text");

        cut.WaitForAssertion(() => Assert.Equal(expected, cut.Find("fieldset > p").TextContent));
        Assert.Empty(cut.FindAll(".search-results"));
    }

    /// <summary>
    /// The cover is stored first, then the series, its edition and its volumes are created in one request, and the series is opened
    /// </summary>
    [Fact]
    public void SeriesIsCreatedWithEditionAndVolumes()
    {
        var cut = RenderForm();

        Assert.Empty(CoverRequests);
        Assert.Empty(SentCommands);

        cut.Find("#add-series-name").Change("Edition");
        cut.Find("#add-series-language").Change("De");
        cut.Find("#add-series-publisher").Change("Publisher");
        cut.Find("#add-series-special-edition").Change(true);
        cut.Find("#add-series-volume-count").Change("3");
        cut.Find("form").Submit();

        cut.WaitForAssertion(() => Assert.NotEmpty(Navigation.History));

        Assert.Equal([HttpMethod.Get, HttpMethod.Put, HttpMethod.Post, HttpMethod.Get], Server.Requests.Select(request => request.Method));

        var commands = Assert.Single(SentCommands);
        var series = Assert.IsType<CreateSeriesCommand>(commands[0]);

        // The entered number of volumes differs from the one of AniList, which belongs to the series.
        Assert.Equal((AddSeriesTestData.AniListMediaId, SeriesType.LightNovel, 12, PublicationStatus.Hiatus),
                     (series.AniListMediaId, series.Type, series.AniListVolumeCount, series.PublicationStatus));
        Assert.Equal(("Romaji", "English", "Native"), (series.TitleRomaji, series.TitleEnglish, series.TitleNative));
        Assert.Equal($"{AddSeriesTestData.CoverPath}/{series.CoverImageId}", Assert.Single(CoverRequests));

        var edition = Assert.IsType<CreateEditionCommand>(commands[1]);

        Assert.Equal((series.EntityId, "Edition", EditionLanguage.De, "Publisher", true),
                     (edition.SeriesId, edition.Name, edition.Language, edition.Publisher, edition.IsSpecialEdition));

        var volumes = commands.Skip(2).Cast<CreateVolumeCommand>().ToList();

        Assert.Equal([1m, 2m, 3m], volumes.Select(volume => volume.Number));
        Assert.All(volumes, volume => Assert.Equal(edition.EntityId, volume.EditionId));
        AssertOpened(series.EntityId);
    }

    /// <summary>
    /// The number of volumes of AniList is suggested, but can be cleared to create no volumes
    /// </summary>
    [Fact]
    public void VolumeCountIsPrefilledAndOptional()
    {
        var cut = RenderForm();

        Assert.Equal("12", cut.Find("#add-series-volume-count").GetAttribute("value"));

        cut.Find("#add-series-name").Change("Edition");
        cut.Find("#add-series-volume-count").Change(string.Empty);
        cut.Find("form").Submit();

        cut.WaitForAssertion(() => Assert.NotEmpty(Navigation.History));

        Assert.Equal([typeof(CreateSeriesCommand), typeof(CreateEditionCommand)], Assert.Single(SentCommands).Select(command => command.GetType()));
    }

    /// <summary>
    /// Invalid input is reported at its field, and nothing is sent
    /// </summary>
    /// <param name="name">Name of the edition</param>
    /// <param name="publisherLength">Length of the publisher</param>
    /// <param name="volumeCount">Number of volumes</param>
    /// <param name="expected">Expected error</param>
    [Theory]
    [InlineData("  ", 0, "1", "Enter a name with at most 200 characters.")]
    [InlineData(null, 0, "1", "Enter a name with at most 200 characters.")]
    [InlineData("Edition", 201, "1", "Enter a publisher with at most 200 characters.")]
    [InlineData("Edition", 0, "-1", "Enter a number between 0 and 500.")]
    [InlineData("Edition", 0, "501", "Enter a number between 0 and 500.")]
    public void InvalidInputIsNotSent(string? name, int publisherLength, string volumeCount, string expected)
    {
        var cut = RenderForm();

        cut.Find("#add-series-name").Change(name ?? new string('a', EditionLimits.NameLength + 1));
        cut.Find("#add-series-publisher").Change(new string('a', publisherLength));
        cut.Find("#add-series-volume-count").Change(volumeCount);

        Assert.Empty(cut.FindAll("[role=alert]"));

        cut.Find("form").Submit();

        Assert.Equal(expected, cut.Find(".form__field [role=alert]").TextContent);
        Assert.Single(cut.FindAll("[role=alert]"));
        Assert.Empty(CoverRequests);
        Assert.Empty(SentCommands);
    }

    /// <summary>
    /// A number of volumes that cannot be read is also reported when going without a cover, which skips the validation of the browser
    /// </summary>
    /// <remarks>
    /// A number field would report such a text as an empty value, which means that no volumes are created. The test passes the text
    /// directly to the page, so it has to check the type of the field.
    /// </remarks>
    [Fact]
    public void UnreadableVolumeCountIsNotSentWithoutCover()
    {
        StubCover(HttpStatusCode.BadGateway);

        var cut = RenderForm();

        Assert.Equal("text", cut.Find("#add-series-volume-count").GetAttribute("type"));

        Create(cut);

        cut.WaitForElement("#add-series-without-cover");
        cut.Find("#add-series-volume-count").Change("1e");
        cut.Find("#add-series-without-cover").Click();

        Assert.Equal("Enter a number between 0 and 500.", cut.Find(".form__field [role=alert]").TextContent);
        Assert.Equal("1e", cut.Find("#add-series-volume-count").GetAttribute("value"));
        Assert.Empty(SentCommands);
        Assert.Empty(Navigation.History);
    }

    /// <summary>
    /// If a value the user cannot change is invalid, nothing is sent, because the server would create the rest
    /// </summary>
    [Fact]
    public void InvalidCommandsAreNotSent()
    {
        StubSearch(AddSeriesTestData.CreateMedia(new string('a', SeriesLimits.TitleLength + 1)));

        var cut = RenderForm();

        Create(cut);

        AssertProblem(cut, "The series could not be created. It is not part of the collection.");
        Assert.Empty(CoverRequests);
        Assert.Empty(SentCommands);
    }

    /// <summary>
    /// Selecting a series that is already part of the collection opens it
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task ExistingSeriesIsOpened()
    {
        var series = AddStoredSeries();

        Assert.True(await Services.GetRequiredService<SyncService>().PullAsync());

        var cut = Render<AddSeriesPage>();

        Search(cut, "text");

        await cut.WaitForElement(".search-results__item").ClickAsync();

        AssertOpened(series.Id);
        Assert.Empty(CoverRequests);
        Assert.Empty(SentCommands);
    }

    /// <summary>
    /// If another user has added the series in the meantime, it is opened
    /// </summary>
    [Fact]
    public void SeriesAddedByOtherUserIsOpened()
    {
        var series = AddStoredSeries();

        StubCommands(RejectSeries(SyncCommandError.DuplicateAniListMediaId));

        var cut = RenderForm();

        Create(cut);

        cut.WaitForAssertion(() => Assert.NotEmpty(Navigation.History));
        AssertOpened(series.Id);
    }

    /// <summary>
    /// If another user has added the series in the meantime, but it cannot be received, this is reported
    /// </summary>
    [Fact]
    public void SeriesAddedByOtherUserIsReportedWithoutPull()
    {
        StubCommands(RejectSeries(SyncCommandError.DuplicateAniListMediaId));
        Server.Fail(HttpMethod.Get, ChangesPath);

        var cut = RenderForm();

        Create(cut);

        AssertProblem(cut, "This series is already part of the collection.");
        AssertEditable(cut);
        Assert.Empty(Navigation.History);
    }

    /// <summary>
    /// If the server does not answer, only the same commands can be sent again, so nothing is created twice
    /// </summary>
    [Fact]
    public void UnansweredCreationIsRepeatedWithSameCommands()
    {
        Server.Respond(HttpMethod.Post,
                       CommandsPath,
                       _ =>
                       {
                           Apply(ReadCommands(Server.Requests[^1].Body));

                           throw new HttpRequestException("The answer is lost.");
                       });
        Server.Fail(HttpMethod.Get, ChangesPath);

        var cut = RenderForm();

        Create(cut);

        AssertProblem(cut, "It is not certain that everything was saved. Try again; nothing will be created twice.");
        Assert.True(cut.Find("#add-series-values").HasAttribute("disabled"));
        Assert.False(cut.Find("fieldset").HasAttribute("disabled"));
        Assert.Empty(cut.FindAll("#add-series-choose-other"));
        Assert.Equal("Try again", cut.Find("button[type=submit]").TextContent);
        Assert.Empty(Navigation.History);

        StubCommands(_ => null);
        StubChanges();

        cut.Find("form").Submit();

        cut.WaitForAssertion(() => Assert.NotEmpty(Navigation.History));

        Assert.Equal(2, SentCommands.Count);
        Assert.Equal(SentCommands[0], SentCommands[1]);
        Assert.Single(CoverRequests);
        AssertOpened(SentCommands[0][0].EntityId);
    }

    /// <summary>
    /// After a rejection the values are kept, and creating the series again uses a new cover and new commands
    /// </summary>
    [Fact]
    public void RejectedCreationStartsAnew()
    {
        StubCommands(RejectSeries(SyncCommandError.CoverNotFound));

        var cut = RenderForm();

        Create(cut);

        AssertProblem(cut, "The series could not be created. It is not part of the collection.");
        AssertEditable(cut);
        Assert.Equal("Edition", cut.Find("#add-series-name").GetAttribute("value"));
        Assert.Equal("Create series", cut.Find("button[type=submit]").TextContent);

        StubCommands(_ => null);

        cut.Find("#add-series-name").Change("Changed");
        cut.Find("form").Submit();

        cut.WaitForAssertion(() => Assert.NotEmpty(Navigation.History));

        Assert.Equal(2, SentCommands.Count);
        Assert.Empty(SentCommands[0].Select(command => command.CommandId).Intersect(SentCommands[1].Select(command => command.CommandId)));
        Assert.Equal("Changed", Assert.IsType<CreateEditionCommand>(SentCommands[1][1]).Name);
        Assert.Equal(2, CoverRequests.Distinct().Count());
        Assert.EndsWith($"/{GetCoverImageId(SentCommands[1])}", CoverRequests[1], StringComparison.Ordinal);
    }

    /// <summary>
    /// If the series was created without some of its volumes, it is linked, and repeating the creation is not offered
    /// </summary>
    [Fact]
    public void PartlyCreatedSeriesIsLinked()
    {
        StubCommands(command => command is CreateVolumeCommand
                                    ? SyncCommandError.Deleted
                                    : null);

        var cut = RenderForm();

        Create(cut);

        var link = cut.WaitForElement("fieldset p a");

        Assert.Equal($"series/{SentCommands[0][0].EntityId}", link.GetAttribute("href"));
        Assert.Equal("The series was created, but its edition or some of its volumes were not.", cut.Find("[role=alert]").TextContent);
        Assert.Empty(cut.FindAll("form"));
        Assert.Empty(Navigation.History);

        cut.Find("#add-series-choose-other").Click();

        Assert.Single(cut.FindAll(".search-results__item"));
    }

    /// <summary>
    /// If another user has deleted the series before the creation was confirmed, it is not opened
    /// </summary>
    [Fact]
    public void SeriesDeletedInMeantimeIsNotOpened()
    {
        Server.Respond(HttpMethod.Post,
                       CommandsPath,
                       _ =>
                       {
                           var commands = ReadCommands(Server.Requests[^1].Body);

                           Apply(commands);
                           Apply([
                                     new DeleteSeriesCommand
                                     {
                                         EntityId = commands[0].EntityId,
                                         BaseVersion = 1
                                     }
                                 ]);

                           throw new HttpRequestException("The answer is lost.");
                       });

        var cut = RenderForm();

        Create(cut);

        AssertProblem(cut, "It is not certain that everything was saved. Try again; nothing will be created twice.");

        StubCommands(_ => null);

        cut.Find("form").Submit();

        AssertProblem(cut, "The series could not be created. It is not part of the collection.");
        AssertEditable(cut);
        Assert.Empty(Navigation.History);
    }

    /// <summary>
    /// If the cover cannot be loaded, nothing is created until the user decides to go without it
    /// </summary>
    [Fact]
    public void UnavailableCoverCanBeSkipped()
    {
        StubCover(HttpStatusCode.BadGateway);

        var cut = RenderForm();

        Create(cut);

        AssertProblem(cut, "The cover could not be loaded from AniList. Nothing has been created yet.");
        AssertEditable(cut);
        Assert.Empty(SentCommands);

        cut.Find("#add-series-without-cover").Click();

        cut.WaitForAssertion(() => Assert.NotEmpty(Navigation.History));

        Assert.Single(CoverRequests);
        Assert.Null(GetCoverImageId(Assert.Single(SentCommands)));
    }

    /// <summary>
    /// Going without a cover applies to one attempt only, so the next one after a rejection stores it again
    /// </summary>
    [Fact]
    public void SkippingCoverAppliesToOneAttempt()
    {
        StubCover(HttpStatusCode.BadGateway);
        StubCommands(RejectSeries(SyncCommandError.Invalid));

        var cut = RenderForm();

        Create(cut);

        cut.WaitForElement("#add-series-without-cover").Click();

        AssertProblem(cut, "The series could not be created. It is not part of the collection.");

        StubCover(HttpStatusCode.Created);
        StubCommands(_ => null);

        cut.Find("form").Submit();

        cut.WaitForAssertion(() => Assert.NotEmpty(Navigation.History));

        Assert.Equal(2, CoverRequests.Count);
        Assert.NotNull(GetCoverImageId(SentCommands[1]));
    }

    /// <summary>
    /// Storing the cover can be repeated: under the same identifier if the server did not answer, and under a new one if it refused the first
    /// </summary>
    /// <param name="statusCode">Status code of the first answer, or <see langword="null"/> if there is none</param>
    /// <param name="keepsId">Whether the identifier stays the same</param>
    /// <param name="expected">Expected text</param>
    [Theory]
    [InlineData(null, true, "The server could not be reached. Nothing has been created yet.")]
    [InlineData(HttpStatusCode.Conflict, false, "The cover could not be loaded from AniList. Nothing has been created yet.")]
    [InlineData(HttpStatusCode.BadGateway, false, "The cover could not be loaded from AniList. Nothing has been created yet.")]
    public void CoverCanBeRetried(HttpStatusCode? statusCode, bool keepsId, string expected)
    {
        StubCover(statusCode);

        var cut = RenderForm();

        Create(cut);

        AssertProblem(cut, expected);
        AssertEditable(cut);
        Assert.Equal("Try again", cut.Find("button[type=submit]").TextContent);
        Assert.Empty(SentCommands);

        StubCover(HttpStatusCode.Created);

        cut.Find("#add-series-name").Change("Changed");
        cut.Find("form").Submit();

        cut.WaitForAssertion(() => Assert.NotEmpty(Navigation.History));

        Assert.Equal(2, CoverRequests.Count);
        Assert.Equal(keepsId, CoverRequests[0] == CoverRequests[1]);

        var commands = Assert.Single(SentCommands);

        Assert.EndsWith($"/{GetCoverImageId(commands)}", CoverRequests[1], StringComparison.Ordinal);
        Assert.Equal("Changed", Assert.IsType<CreateEditionCommand>(commands[1]).Name);
    }

    /// <summary>
    /// While offline the page shows a notice and sends nothing, but keeps the entered values until the connection returns
    /// </summary>
    [Fact]
    public void PageIsDisabledWhileOffline()
    {
        var connectivity = Services.GetRequiredService<ConnectivityService>();

        connectivity.OnConnectivityChanged(false);

        var cut = Render<AddSeriesPage>();

        AssertOffline(cut);
        Search(cut, "text");
        Assert.Empty(Server.Requests);

        connectivity.OnConnectivityChanged(true);

        cut.WaitForAssertion(() => Assert.False(cut.Find("fieldset").HasAttribute("disabled")));
        Assert.Empty(cut.FindAll(".callout"));
        Assert.Equal("text", cut.Find("#add-series-query").GetAttribute("value"));

        cut.Find("form").Submit();
        cut.WaitForElement(".search-results__item");

        connectivity.OnConnectivityChanged(false);

        cut.WaitForAssertion(() => AssertOffline(cut));
        cut.Find(".search-results__item").Click();
        Assert.Empty(cut.FindAll("#add-series-name"));

        connectivity.OnConnectivityChanged(true);

        cut.Find(".search-results__item").Click();
        cut.Find("#add-series-name").Change("Edition");

        connectivity.OnConnectivityChanged(false);

        cut.WaitForAssertion(() => AssertOffline(cut));
        cut.Find("form").Submit();
        Assert.Empty(CoverRequests);
        Assert.Empty(SentCommands);

        connectivity.OnConnectivityChanged(true);

        cut.WaitForAssertion(() => Assert.False(cut.Find("fieldset").HasAttribute("disabled")));
        Assert.Equal("Edition", cut.Find("#add-series-name").GetAttribute("value"));
    }

    /// <summary>
    /// If the user leaves the page while the series is being created, the series is not opened
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task LeftPageDoesNotNavigate()
    {
        var answer = new TaskCompletionSource<HttpResponseMessage>();

        Server.RespondAsync(HttpMethod.Post, CommandsPath, _ => answer.Task);

        var cut = RenderForm();

        cut.Find("#add-series-name").Change("Edition");

        var creation = cut.Find("form").SubmitAsync();

        cut.WaitForAssertion(() => Assert.Single(SentCommands));
        Assert.True(cut.Find("fieldset").HasAttribute("disabled"));
        Assert.Equal("Creating…", cut.Find("button[type=submit]").TextContent);

        await DisposeComponentsAsync();

        answer.SetResult(CreateResponse(SentCommands[0], _ => null));

        await creation;

        Assert.NotNull(Services.GetRequiredService<CollectionStore>().FindSeries(SentCommands[0][0].EntityId));
        Assert.Empty(Navigation.History);
    }

    /// <summary>
    /// Reads the commands of a request
    /// </summary>
    /// <param name="body">Body of the request</param>
    /// <returns>The commands</returns>
    private static IReadOnlyList<SyncCommand> ReadCommands(string? body)
    {
        return JsonSerializer.Deserialize<SyncCommandsRequest>(body ?? string.Empty, JsonSerializerOptions.Web)?.Commands ?? [];
    }

    /// <summary>
    /// Gets the cover a request assigned to the series
    /// </summary>
    /// <param name="commands">Commands of the request</param>
    /// <returns>The identifier of the cover, or <see langword="null"/> if there is none</returns>
    private static Guid? GetCoverImageId(IReadOnlyList<SyncCommand> commands)
    {
        return Assert.IsType<CreateSeriesCommand>(commands[0]).CoverImageId;
    }

    /// <summary>
    /// Lets the server reject the series and therefore also its edition and volumes, whose parent is missing
    /// </summary>
    /// <param name="error">Reason of rejecting the series</param>
    /// <returns>Function returning the reason of rejecting a command</returns>
    private static Func<SyncCommand, SyncCommandError?> RejectSeries(SyncCommandError error)
    {
        return command => command is CreateSeriesCommand
                              ? error
                              : SyncCommandError.NotFound;
    }

    /// <summary>
    /// Enters a search text and submits it
    /// </summary>
    /// <param name="cut">Rendered page</param>
    /// <param name="query">Search text</param>
    private static void Search(IRenderedComponent<AddSeriesPage> cut, string query)
    {
        cut.Find("#add-series-query").Change(query);
        cut.Find("form").Submit();
    }

    /// <summary>
    /// Enters the name of the edition and creates the series
    /// </summary>
    /// <param name="cut">Rendered page showing the form</param>
    private static void Create(IRenderedComponent<AddSeriesPage> cut)
    {
        cut.Find("#add-series-name").Change("Edition");
        cut.Find("form").Submit();
    }

    /// <summary>
    /// Asserts the text describing why the series was not created
    /// </summary>
    /// <param name="cut">Rendered page</param>
    /// <param name="expected">Expected text</param>
    private static void AssertProblem(IRenderedComponent<AddSeriesPage> cut, string expected)
    {
        cut.WaitForAssertion(() => Assert.Equal(expected, cut.Find("#add-series-problem").TextContent));
    }

    /// <summary>
    /// Asserts that the form can be changed and another series can be chosen
    /// </summary>
    /// <param name="cut">Rendered page</param>
    private static void AssertEditable(IRenderedComponent<AddSeriesPage> cut)
    {
        Assert.All(cut.FindAll("fieldset"), fieldset => Assert.False(fieldset.HasAttribute("disabled")));
        Assert.Single(cut.FindAll("#add-series-choose-other"));
    }

    /// <summary>
    /// Asserts that the page is disabled and explains why
    /// </summary>
    /// <param name="cut">Rendered page</param>
    private static void AssertOffline(IRenderedComponent<AddSeriesPage> cut)
    {
        Assert.Equal("You are offline. This feature needs a connection to the server.", cut.Find("[role=status]").TextContent);
        Assert.True(cut.Find("fieldset").HasAttribute("disabled"));
    }

    /// <summary>
    /// Opens the page, searches and selects the only result
    /// </summary>
    /// <returns>The page showing the form of the edition</returns>
    private IRenderedComponent<AddSeriesPage> RenderForm()
    {
        var cut = Render<AddSeriesPage>();

        Search(cut, "text");

        cut.WaitForElement(".search-results__item").Click();
        cut.WaitForElement("#add-series-name");

        return cut;
    }

    /// <summary>
    /// Asserts that the last navigation opened a series
    /// </summary>
    /// <param name="id">Identifier of the series</param>
    private void AssertOpened(Guid id)
    {
        Assert.Equal($"series/{id}", Assert.Single(Navigation.History).Uri);
    }

    /// <summary>
    /// Adds the series of the search result to the server
    /// </summary>
    /// <returns>The series</returns>
    private SeriesDto AddStoredSeries()
    {
        var series = SyncTestData.CreateSeries(AddSeriesTestData.AniListMediaId);

        _stored.Series.Add(series.Id, series);

        return series;
    }

    /// <summary>
    /// Lets the search return results
    /// </summary>
    /// <param name="media">Search results</param>
    private void StubSearch(params AniListMediaResponse[] media)
    {
        Server.Respond(HttpMethod.Get, SearchPath, HttpStatusCode.OK, media);
    }

    /// <summary>
    /// Lets the server answer requests to store the cover
    /// </summary>
    /// <param name="statusCode">Status code, or <see langword="null"/> if the server does not answer</param>
    private void StubCover(HttpStatusCode? statusCode)
    {
        Server.RespondToPrefix(HttpMethod.Put,
                               $"{AddSeriesTestData.CoverPath}/",
                               _ => new HttpResponseMessage(statusCode ?? throw new HttpRequestException("The server cannot be reached.")));
    }

    /// <summary>
    /// Lets the server execute commands
    /// </summary>
    /// <param name="reject">Returns the reason of rejecting a command, or <see langword="null"/> to apply it</param>
    private void StubCommands(Func<SyncCommand, SyncCommandError?> reject)
    {
        Server.Respond(HttpMethod.Post, CommandsPath, _ => CreateResponse(ReadCommands(Server.Requests[^1].Body), reject));
    }

    /// <summary>
    /// Lets the change feed return the collection stored on the server
    /// </summary>
    private void StubChanges()
    {
        Server.Respond(HttpMethod.Get,
                       ChangesPath,
                       _ => new HttpResponseMessage(HttpStatusCode.OK)
                            {
                                Content = JsonContent.Create(SyncTestData.CreateChanges(1, [.. _stored.Series.Values, .. _stored.Editions.Values, .. _stored.Volumes.Values]))
                            });
    }

    /// <summary>
    /// Executes commands on the server and creates the answer; commands applied before are reported as duplicates
    /// </summary>
    /// <param name="commands">Commands</param>
    /// <param name="reject">Returns the reason of rejecting a command, or <see langword="null"/> to apply it</param>
    /// <returns>The answer</returns>
    private HttpResponseMessage CreateResponse(IReadOnlyList<SyncCommand> commands, Func<SyncCommand, SyncCommandError?> reject)
    {
        var results = new List<SyncCommandResult>();

        foreach (var command in commands)
        {
            var isDuplicate = _stored.Series.ContainsKey(command.EntityId) || _stored.Editions.ContainsKey(command.EntityId) || _stored.Volumes.ContainsKey(command.EntityId);
            var error = isDuplicate ? null : reject(command);

            if (isDuplicate == false && error == null)
            {
                Apply([command]);
            }

            results.Add(new SyncCommandResult
                        {
                            CommandId = command.CommandId,
                            Status = (isDuplicate, error) switch
                                     {
                                         (true, _) => SyncCommandStatus.Duplicate,
                                         (_, null) => SyncCommandStatus.Applied,
                                         _ => SyncCommandStatus.Rejected
                                     },
                            Error = error
                        });
        }

        return new HttpResponseMessage(HttpStatusCode.OK)
               {
                   Content = JsonContent.Create(new SyncCommandsResponse
                                                {
                                                    Results = results
                                                })
               };
    }

    /// <summary>
    /// Changes the collection stored on the server
    /// </summary>
    /// <param name="commands">Commands</param>
    private void Apply(IReadOnlyList<SyncCommand> commands)
    {
        foreach (var command in commands)
        {
            CommandProjection.Apply(_stored, command, DateTimeOffset.UnixEpoch);
        }
    }

    #endregion // Methods
}