using Bunit;

using Microsoft.Extensions.DependencyInjection;

using Tsundoku.Client.Features.Series;
using Tsundoku.Client.Features.Sync;
using Tsundoku.Client.Tests.Features.Sync;
using Tsundoku.Client.Tests.Infrastructure;
using Tsundoku.Shared.Features.Series;
using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Client.Tests.Features.Series;

/// <summary>
/// Tests the overview of the collection
/// </summary>
public sealed class SeriesListPageTests : ClientTestContext
{
    #region Properties

    /// <summary>
    /// Store the page reads from
    /// </summary>
    private CollectionStore Store => Services.GetRequiredService<CollectionStore>();

    #endregion // Properties

    #region Methods

    /// <summary>
    /// The page links to the page that adds a series
    /// </summary>
    [Fact]
    public void AddSeriesPageIsLinked()
    {
        var cut = Render<SeriesListPage>();

        Assert.Equal("Add series", cut.Find("a[href='series/new']").TextContent);
    }

    /// <summary>
    /// A series links to its page and shows its cover, its title and the volumes per language
    /// </summary>
    [Fact]
    public void SeriesShowsCoverTitleAndVolumes()
    {
        var series = SyncTestData.CreateSeries() with
                                                 {
                                                     CoverImageId = Guid.CreateVersion7(),
                                                     TitleRomaji = "Frieren"
                                                 };
        var seriesWithoutCover = SyncTestData.CreateSeries(2) with
                                                              {
                                                                  TitleRomaji = "Naruto"
                                                              };
        var edition = SyncTestData.CreateEdition(series);
        var received = SyncTestData.CreateVolume(edition) with
                                                          {
                                                              Status = VolumeStatus.Received
                                                          };

        Store.ApplyChanges(SyncTestData.CreateChanges(1, series, seriesWithoutCover, edition, received, SyncTestData.CreateVolume(edition, 2)), []);

        var cut = Render<SeriesListPage>();
        var item = cut.Find($"a[href='series/{series.Id}']");
        var itemWithoutCover = cut.Find($"a[href='series/{seriesWithoutCover.Id}']");

        Assert.Equal($"/api/covers/{series.CoverImageId}", item.QuerySelector("img")?.GetAttribute("src"));
        Assert.Equal("Frieren", item.QuerySelector(".media-summary__title")?.TextContent);
        Assert.Equal(["German: 1 of 2 received"], item.QuerySelectorAll(".media-summary__detail").Select(detail => detail.TextContent));
        Assert.Null(itemWithoutCover.QuerySelector("img"));
        Assert.Equal("Naruto", itemWithoutCover.QuerySelector(".media-summary__title")?.TextContent);
    }

    /// <summary>
    /// The search and every filter narrow the list without a request to the server
    /// </summary>
    [Fact]
    public void SearchAndFiltersSendNoRequests()
    {
        LoadCollection();

        var cut = Render<SeriesListPage>();

        Assert.Equal(["Alpha", "Beta", "Gamma"], GetTitles(cut));

        cut.Find("#collection-search").Input("BET");
        Assert.Equal(["Beta"], GetTitles(cut));

        cut.Find("#collection-search").Input(string.Empty);
        Assert.Equal(["Alpha", "Beta", "Gamma"], GetTitles(cut));

        cut.Find("#collection-type").Change(nameof(SeriesType.LightNovel));
        Assert.Equal(["Beta"], GetTitles(cut));

        cut.Find("#collection-type").Change(string.Empty);
        Assert.Equal(["Alpha", "Beta", "Gamma"], GetTitles(cut));

        cut.Find("#collection-language").Change(nameof(EditionLanguage.En));
        Assert.Equal(["Gamma"], GetTitles(cut));

        cut.Find("#collection-language").Change(string.Empty);
        Assert.Equal(["Alpha", "Beta", "Gamma"], GetTitles(cut));

        cut.Find("#collection-missing").Change(true);
        Assert.Equal(["Alpha"], GetTitles(cut));

        cut.Find("#collection-missing").Change(false);
        Assert.Equal(["Alpha", "Beta", "Gamma"], GetTitles(cut));

        cut.Find("#collection-open-orders").Change(true);
        Assert.Equal(["Alpha", "Beta"], GetTitles(cut));

        cut.Find("#collection-open-orders").Change(false);
        Assert.Equal(["Alpha", "Beta", "Gamma"], GetTitles(cut));

        Assert.Empty(Server.Requests);
    }

    /// <summary>
    /// The page reports that no series matches and keeps the controls
    /// </summary>
    [Fact]
    public void NoMatchesAreReported()
    {
        LoadCollection();

        var cut = Render<SeriesListPage>();

        cut.Find("#collection-search").Input("unknown");

        Assert.Equal("No series matches the search and the filters.", cut.Find("[role='status']").TextContent);
        Assert.Empty(cut.FindAll(".series-list"));
        Assert.Equal("unknown", cut.Find("#collection-search").GetAttribute("value"));
    }

    /// <summary>
    /// The page reports an empty collection instead of offering a search
    /// </summary>
    [Fact]
    public void EmptyCollectionIsReported()
    {
        Store.ApplyChanges(SyncTestData.CreateChanges(0), []);

        var cut = Render<SeriesListPage>();

        Assert.Contains("The collection does not contain any series yet.", cut.Markup, StringComparison.Ordinal);
        Assert.Empty(cut.FindAll("#collection-search"));
    }

    /// <summary>
    /// The page shows that the collection is loading and then the series as soon as they have arrived
    /// </summary>
    [Fact]
    public void LoadingIsShownUntilCollectionIsLoaded()
    {
        var cut = Render<SeriesListPage>();

        Assert.Single(cut.FindAll(".loading-indicator"));
        Assert.Empty(cut.FindAll(".series-list"));

        LoadCollection();

        cut.WaitForAssertion(() => Assert.Equal(["Alpha", "Beta", "Gamma"], GetTitles(cut)));

        Assert.Empty(cut.FindAll(".loading-indicator"));
    }

    /// <summary>
    /// A failed load is reported with a button that reloads the application
    /// </summary>
    [Fact]
    public void LoadFailureOffersReload()
    {
        var cut = Render<SeriesListPage>();

        Store.ReportLoadFailure();

        cut.WaitForAssertion(() => Assert.StartsWith("The collection could not be loaded", cut.Find("[role='alert']").TextContent, StringComparison.Ordinal));

        Assert.Empty(cut.FindAll(".loading-indicator"));

        cut.Find("button").Click();

        Assert.True(Navigation.History.First().Options.ForceLoad);
    }

    /// <summary>
    /// A changed status is counted at once, before the server has confirmed it
    /// </summary>
    [Fact]
    public void ChangedStatusUpdatesCounts()
    {
        var series = SyncTestData.CreateSeries();
        var edition = SyncTestData.CreateEdition(series);
        var volume = SyncTestData.CreateVolume(edition);

        Store.ApplyChanges(SyncTestData.CreateChanges(1, series, edition, volume), []);

        var cut = Render<SeriesListPage>();

        Assert.Equal("German: 0 of 1 received", cut.Find(".series-list .media-summary__detail").TextContent);

        Store.AddPending([SyncTestData.CreateStatusCommand(volume, VolumeStatus.Received)], DateTimeOffset.UnixEpoch);

        cut.WaitForAssertion(() => Assert.Equal("German: 1 of 1 received", cut.Find(".series-list .media-summary__detail").TextContent));
    }

    /// <summary>
    /// A series no longer has open orders as soon as its ordered volume is received, before the server has confirmed it
    /// </summary>
    [Fact]
    public void OpenOrdersFilterFollowsPendingCommands()
    {
        var series = SyncTestData.CreateSeries();
        var edition = SyncTestData.CreateEdition(series);
        var volume = SyncTestData.CreateVolume(edition) with
                                                        {
                                                            Status = VolumeStatus.Ordered
                                                        };
        var order = SyncTestData.CreateOrder();

        Store.ApplyChanges(SyncTestData.CreateChanges(1, series, edition, volume, order, SyncTestData.CreateOrderItem(order.Id, volume.Id)), []);

        var cut = Render<SeriesListPage>();

        cut.Find("#collection-open-orders").Change(true);

        Assert.Equal(["Series"], GetTitles(cut));

        Store.AddPending([SyncTestData.CreateStatusCommand(volume, VolumeStatus.Received)], DateTimeOffset.UnixEpoch);

        cut.WaitForAssertion(() => Assert.Equal("No series matches the search and the filters.", cut.Find("[role='status']").TextContent));
    }

    /// <summary>
    /// The search and the filters are still applied and visible after the user has left the page and returned
    /// </summary>
    /// <returns>A task representing the asynchronous operation</returns>
    [Fact]
    public async Task FilterIsKeptWhenPageIsReopened()
    {
        LoadCollection();

        var cut = Render<SeriesListPage>();

        cut.Find("#collection-search").Input("a");
        cut.Find("#collection-type").Change(nameof(SeriesType.Manga));
        cut.Find("#collection-language").Change(nameof(EditionLanguage.De));
        cut.Find("#collection-missing").Change(true);
        cut.Find("#collection-open-orders").Change(true);

        await DisposeComponentsAsync();

        var reopened = Render<SeriesListPage>();

        Assert.Equal("a", reopened.Find("#collection-search").GetAttribute("value"));
        Assert.Equal(nameof(SeriesType.Manga), reopened.Find("#collection-type").GetAttribute("value"));
        Assert.Equal(nameof(EditionLanguage.De), reopened.Find("#collection-language").GetAttribute("value"));
        Assert.True(reopened.Find("#collection-missing").HasAttribute("checked"));
        Assert.True(reopened.Find("#collection-open-orders").HasAttribute("checked"));
        Assert.Equal(["Alpha"], GetTitles(reopened));
    }

    /// <summary>
    /// Gets the titles of the listed series
    /// </summary>
    /// <param name="cut">Rendered page</param>
    /// <returns>The titles in the order of the list</returns>
    private static IEnumerable<string> GetTitles(IRenderedComponent<SeriesListPage> cut)
    {
        return cut.FindAll(".series-list .media-summary__title")
                  .Select(title => title.TextContent);
    }

    /// <summary>
    /// Loads three series: Alpha is a German manga with a missing volume, Beta a German light novel and Gamma an English manga, both without missing volumes; Alpha and Beta have an open order
    /// </summary>
    private void LoadCollection()
    {
        var alpha = SyncTestData.CreateSeries() with
                                                {
                                                    TitleRomaji = "Alpha"
                                                };
        var beta = SyncTestData.CreateSeries(2) with
                                                {
                                                    TitleRomaji = "Beta",
                                                    Type = SeriesType.LightNovel
                                                };
        var gamma = SyncTestData.CreateSeries(3) with
                                                 {
                                                     TitleRomaji = "Gamma"
                                                 };
        var alphaEdition = SyncTestData.CreateEdition(alpha);
        var betaEdition = SyncTestData.CreateEdition(beta);
        var gammaEdition = SyncTestData.CreateEdition(gamma) with
                                                             {
                                                                 Language = EditionLanguage.En
                                                             };
        var alphaOrderedVolume = SyncTestData.CreateVolume(alphaEdition, 2) with
                                                                            {
                                                                                Status = VolumeStatus.Ordered
                                                                            };
        var betaOrderedVolume = SyncTestData.CreateVolume(betaEdition, 2) with
                                                                          {
                                                                              Status = VolumeStatus.Ordered
                                                                          };
        var betaVolume = SyncTestData.CreateVolume(betaEdition) with
                                                                {
                                                                    Status = VolumeStatus.Received
                                                                };
        var gammaVolume = SyncTestData.CreateVolume(gammaEdition) with
                                                                  {
                                                                      Status = VolumeStatus.Received
                                                                  };
        var order = SyncTestData.CreateOrder();

        Store.ApplyChanges(SyncTestData.CreateChanges(1,
                                                      gamma,
                                                      beta,
                                                      alpha,
                                                      alphaEdition,
                                                      betaEdition,
                                                      gammaEdition,
                                                      SyncTestData.CreateVolume(alphaEdition),
                                                      betaVolume,
                                                      gammaVolume,
                                                      alphaOrderedVolume,
                                                      betaOrderedVolume,
                                                      order,
                                                      SyncTestData.CreateOrderItem(order.Id, alphaOrderedVolume.Id),
                                                      SyncTestData.CreateOrderItem(order.Id, betaOrderedVolume.Id)),
                           []);
    }

    #endregion // Methods
}