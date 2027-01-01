using System.Globalization;

using AngleSharp.Dom;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

using Tsundoku.Client.Components;
using Tsundoku.Client.Features.Dashboard;
using Tsundoku.Client.Features.Scan;
using Tsundoku.Client.Features.Sync;
using Tsundoku.Client.Features.Volumes;
using Tsundoku.Client.Tests.Features.Sync;
using Tsundoku.Client.Tests.Infrastructure;
using Tsundoku.Shared.Features.Orders;
using Tsundoku.Shared.Features.Series;
using Tsundoku.Shared.Features.Sync;
using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Client.Tests.Features.Dashboard;

/// <summary>
/// Tests the dashboard
/// </summary>
public sealed class DashboardPageTests : ClientTestContext
{
    #region Constants

    /// <summary>
    /// Heading of the releases
    /// </summary>
    private const string ReleasesTitle = "Releases this week";

    /// <summary>
    /// Heading of the overdue deliveries
    /// </summary>
    private const string OverdueDeliveriesTitle = "Overdue deliveries";

    /// <summary>
    /// Heading of the unresolved scans
    /// </summary>
    private const string UnresolvedScansTitle = "Unresolved scans";

    /// <summary>
    /// ISBN of another scan
    /// </summary>
    private const string OtherIsbn = "9783551756367";

    /// <summary>
    /// Text shown if no section has entries
    /// </summary>
    private const string EmptyText = "Nothing needs your attention right now.";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Current date, a Thursday
    /// </summary>
    private static readonly DateOnly _today = new(2026, 12, 17);

    /// <summary>
    /// Provides the time, which only passes when a test sets it
    /// </summary>
    private readonly FakeTimeProvider _timeProvider = new(new DateTimeOffset(2026, 12, 17, 12, 0, 0, TimeSpan.Zero));

    /// <summary>
    /// Series of the volume
    /// </summary>
    private readonly SeriesDto _series = SyncTestData.CreateSeries();

    /// <summary>
    /// Edition of the volume
    /// </summary>
    private readonly EditionDto _edition;

    /// <summary>
    /// Ordered volume without a release date
    /// </summary>
    private readonly VolumeDto _volume;

    /// <summary>
    /// Order containing the volume
    /// </summary>
    private readonly OrderDto _order = SyncTestData.CreateOrder();

    /// <summary>
    /// Open item without an expected delivery date
    /// </summary>
    private readonly OrderItemDto _item;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="DashboardPageTests"/> class
    /// </summary>
    public DashboardPageTests()
    {
        Services.AddSingleton<TimeProvider>(_timeProvider);

        _edition = SyncTestData.CreateEdition(_series);
        _volume = SyncTestData.CreateVolume(_edition) with
                                                      {
                                                          Status = VolumeStatus.Ordered
                                                      };
        _item = SyncTestData.CreateOrderItem(_order.Id, _volume.Id);
    }

    #endregion // Constructor

    #region Properties

    /// <summary>
    /// Store the page reads from
    /// </summary>
    private CollectionStore Store => Services.GetRequiredService<CollectionStore>();

    #endregion // Properties

    #region Methods

    /// <summary>
    /// A release links to its volume and shows its cover, title, edition and release date
    /// </summary>
    [Fact]
    public void ReleaseShowsValues()
    {
        var coverId = Guid.CreateVersion7();

        Load(_volume with
                     {
                         CoverImageId = coverId,
                         ReleaseDate = _today
                     });

        var cut = Render<DashboardPage>();
        var entry = Assert.Single(FindEntries(cut, ReleasesTitle));

        Assert.Equal($"volumes/{_volume.Id}", entry.GetAttribute("href"));
        Assert.Equal("Series – Volume 1", GetTitle(entry));
        Assert.Equal(["Edition", $"Release: {ValueText.FormatDate(_today)}"], GetDetails(entry));
        Assert.Equal($"api/covers/{coverId}", entry.QuerySelector("img")?.GetAttribute("src"));
    }

    /// <summary>
    /// The label of a volume replaces its number
    /// </summary>
    [Fact]
    public void LabelReplacesNumber()
    {
        Load(_volume with
                     {
                         Label = "Box set",
                         ReleaseDate = _today
                     });

        Assert.Equal("Series – Box set", GetTitle(Assert.Single(FindEntries(Render<DashboardPage>(), ReleasesTitle))));
    }

    /// <summary>
    /// An overdue delivery links to its order and shows the title and edition of the volume, the shop and the expected date
    /// </summary>
    [Fact]
    public void OverdueDeliveryShowsValues()
    {
        var expectedDate = _today.AddDays(-1);

        Load(_volume, CreateItem(expectedDate));

        var cut = Render<DashboardPage>();
        var entry = Assert.Single(FindEntries(cut, OverdueDeliveriesTitle));

        Assert.Equal($"orders/{_order.Id}", entry.GetAttribute("href"));
        Assert.Equal("Series – Volume 1", GetTitle(entry));
        Assert.Equal(["Edition", "Shop", $"Expected: {ValueText.FormatDate(expectedDate)}"], GetDetails(entry));
        Assert.Null(entry.QuerySelector("img"));
        Assert.Single(entry.QuerySelectorAll(".media-summary__cover"));
    }

    /// <summary>
    /// A volume that is overdue in two orders is shown once per order
    /// </summary>
    [Fact]
    public void VolumeOverdueInSeveralOrdersIsShownPerOrder()
    {
        var otherOrder = SyncTestData.CreateOrder();

        Load(_volume,
             otherOrder,
             CreateItem(_today.AddDays(-2)),
             SyncTestData.CreateOrderItem(otherOrder.Id, _volume.Id) with
                                                                     {
                                                                         ExpectedDeliveryDate = _today.AddDays(-1)
                                                                     });

        Assert.Equal([$"orders/{_order.Id}", $"orders/{otherOrder.Id}"],
                     FindEntries(Render<DashboardPage>(), OverdueDeliveriesTitle).Select(entry => entry.GetAttribute("href")));
    }

    /// <summary>
    /// A section without entries is not shown
    /// </summary>
    /// <param name="hasRelease">Whether the volume is released this week; otherwise its delivery is overdue</param>
    /// <param name="title">Heading of the only section</param>
    [Theory]
    [InlineData(true, ReleasesTitle)]
    [InlineData(false, OverdueDeliveriesTitle)]
    public void EmptySectionIsHidden(bool hasRelease, string title)
    {
        Load(_volume with
                     {
                         ReleaseDate = hasRelease ? _today : null
                     },
             CreateItem(hasRelease ? null : _today.AddDays(-1)));

        var cut = Render<DashboardPage>();

        Assert.Equal([title], GetSectionTitles(cut));
        Assert.DoesNotContain(EmptyText, cut.Markup, StringComparison.Ordinal);
    }

    /// <summary>
    /// An unresolved scan opens its assignment and shows the date of the scan. The section is the only one, so the empty text is not shown.
    /// Resolved scans are left out
    /// </summary>
    [Fact]
    public void UnresolvedScanShowsValues()
    {
        var scan = SyncTestData.CreateUnresolvedScan();

        Load(scan,
             SyncTestData.CreateUnresolvedScan(OtherIsbn) with
                                                          {
                                                              ResolvedVolumeId = _volume.Id
                                                          });

        var cut = Render<DashboardPage>();
        var entry = Assert.Single(FindEntries(cut, UnresolvedScansTitle));

        Assert.Equal([UnresolvedScansTitle], GetSectionTitles(cut));
        Assert.Equal($"scan?isbn={scan.Isbn}", entry.GetAttribute("href"));
        Assert.Equal($"ISBN {scan.Isbn}", GetTitle(entry));
        Assert.Equal([$"Scanned on {ValueText.FormatDate(new DateOnly(2026, 12, 1))}"], GetDetails(entry));
        Assert.DoesNotContain(EmptyText, cut.Markup, StringComparison.Ordinal);
    }

    /// <summary>
    /// A scan that is only kept in the app is listed with the hint that it can be lost, and disappears when it is dismissed
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task UnsentScanShowsHint()
    {
        Load();

        var queue = Services.GetRequiredService<UnresolvedScanQueue>();
        var cut = Render<DashboardPage>();

        // The stubbed server answers requests it does not know with an error.
        queue.Record(SyncTestData.Isbn);

        cut.WaitForAssertion(() => Assert.StartsWith("The scan has not been sent yet.", Assert.Single(FindEntries(cut, UnresolvedScansTitle)).QuerySelector(".form__error")?.TextContent, StringComparison.Ordinal));

        await queue.DismissAsync(SyncTestData.Isbn);

        cut.WaitForAssertion(() => Assert.Equal(EmptyText, cut.Find("p").TextContent));
    }

    /// <summary>
    /// The page reports that there is nothing to show instead of an empty page
    /// </summary>
    [Fact]
    public void MissingEntriesAreReported()
    {
        Load(_volume, _item);

        var cut = Render<DashboardPage>();

        Assert.Empty(cut.FindAll("section"));
        Assert.Equal(EmptyText, cut.Find("p").TextContent);
    }

    /// <summary>
    /// The week and the overdue deliveries depend on the configured time zone: Sunday evening in UTC is already Monday in Berlin
    /// </summary>
    /// <param name="timeZone">Configured time zone</param>
    /// <param name="releaseDate">Release date of the volume that is shown</param>
    /// <param name="titles">Headings of the sections</param>
    [Theory]
    [InlineData("Europe/Berlin", "2026-12-21", new[] { ReleasesTitle, OverdueDeliveriesTitle })]
    [InlineData("America/New_York", "2026-12-20", new[] { ReleasesTitle })]
    public void WeekAndOverdueFollowConfiguredTimeZone(string timeZone, string releaseDate, string[] titles)
    {
        var sunday = new DateOnly(2026, 12, 20);
        var volumes = new[] { sunday, sunday.AddDays(1) }.Select((date, index) => SyncTestData.CreateVolume(_edition, index + 2) with
                                                                                                                                 {
                                                                                                                                     Status = VolumeStatus.Ordered,
                                                                                                                                     ReleaseDate = date
                                                                                                                                 });

        _timeProvider.SetUtcNow(new DateTimeOffset(2026, 12, 20, 23, 30, 0, TimeSpan.Zero));
        Store.ApplyChanges(SyncTestData.CreateChangesInTimeZone(timeZone, 1, [_series, _edition, _order, _volume, CreateItem(sunday), .. volumes]), []);

        var cut = Render<DashboardPage>();
        var release = Assert.Single(FindEntries(cut, ReleasesTitle));

        Assert.Equal(titles, GetSectionTitles(cut));
        Assert.Equal($"Release: {ValueText.FormatDate(DateOnly.Parse(releaseDate, CultureInfo.InvariantCulture))}", GetDetails(release).Last());
    }

    /// <summary>
    /// A received volume leaves both sections at once, before the server has confirmed it
    /// </summary>
    [Fact]
    public void SectionsFollowPendingCommands()
    {
        var volume = _volume with
                             {
                                 ReleaseDate = _today.AddDays(-2)
                             };

        Load(volume, CreateItem(_today.AddDays(-1)));

        var cut = Render<DashboardPage>();

        Assert.Equal([ReleasesTitle, OverdueDeliveriesTitle], GetSectionTitles(cut));

        Store.AddPending([VolumeCommands.SetStatus(volume, VolumeStatus.Received)], _timeProvider.GetUtcNow());

        cut.WaitForAssertion(() => Assert.Equal(EmptyText, cut.Find("p").TextContent));
        Assert.Empty(GetSectionTitles(cut));
    }

    /// <summary>
    /// The page shows that the collection is loading and then the sections as soon as it has arrived
    /// </summary>
    [Fact]
    public void LoadingIsShownUntilCollectionIsLoaded()
    {
        var cut = Render<DashboardPage>();

        Assert.Single(cut.FindAll(".loading-indicator"));
        Assert.DoesNotContain(EmptyText, cut.Markup, StringComparison.Ordinal);

        Load(_volume with
                     {
                         ReleaseDate = _today
                     });

        cut.WaitForAssertion(() => Assert.Equal([ReleasesTitle], GetSectionTitles(cut)));
        Assert.Empty(cut.FindAll(".loading-indicator"));
    }

    /// <summary>
    /// A failed load is reported with a button that reloads the application
    /// </summary>
    [Fact]
    public void LoadFailureOffersReload()
    {
        var cut = Render<DashboardPage>();

        Store.ReportLoadFailure();

        cut.WaitForAssertion(() => Assert.StartsWith("The collection could not be loaded", cut.Find("[role='alert']").TextContent, StringComparison.Ordinal));

        cut.Find("button").Click();

        Assert.True(Navigation.History.First().Options.ForceLoad);
    }

    /// <summary>
    /// Gets the headings of the sections
    /// </summary>
    /// <param name="cut">Rendered page</param>
    /// <returns>The headings</returns>
    private static IEnumerable<string> GetSectionTitles(IRenderedComponent<DashboardPage> cut)
    {
        return cut.FindAll(".dashboard-section h2")
                  .Select(title => title.TextContent);
    }

    /// <summary>
    /// Finds the entries of a section
    /// </summary>
    /// <param name="cut">Rendered page</param>
    /// <param name="title">Heading of the section</param>
    /// <returns>The links of the entries</returns>
    private static IEnumerable<IElement> FindEntries(IRenderedComponent<DashboardPage> cut, string title)
    {
        return cut.FindAll(".dashboard-section")
                  .Single(section => section.QuerySelector("h2")?.TextContent == title)
                  .QuerySelectorAll("li > a");
    }

    /// <summary>
    /// Gets the title of an entry
    /// </summary>
    /// <param name="entry">Entry</param>
    /// <returns>The title</returns>
    private static string? GetTitle(IElement entry)
    {
        return entry.QuerySelector(".media-summary__title")?.TextContent;
    }

    /// <summary>
    /// Gets the lines below the title of an entry
    /// </summary>
    /// <param name="entry">Entry</param>
    /// <returns>The lines</returns>
    private static IEnumerable<string> GetDetails(IElement entry)
    {
        return entry.QuerySelectorAll(".media-summary__detail")
                    .Select(detail => detail.TextContent);
    }

    /// <summary>
    /// Creates the item with an expected delivery date
    /// </summary>
    /// <param name="expectedDeliveryDate">Expected delivery date</param>
    /// <returns>The item</returns>
    private OrderItemDto CreateItem(DateOnly? expectedDeliveryDate)
    {
        return _item with
                     {
                         ExpectedDeliveryDate = expectedDeliveryDate
                     };
    }

    /// <summary>
    /// Loads the series, its edition, the order and further entities
    /// </summary>
    /// <param name="entities">Further entities</param>
    private void Load(params SyncEntityDto[] entities)
    {
        Store.ApplyChanges(SyncTestData.CreateChanges(1, [_series, _edition, _order, .. entities]), []);
    }

    #endregion // Methods
}