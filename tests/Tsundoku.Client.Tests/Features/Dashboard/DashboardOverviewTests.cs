using System.Globalization;

using Tsundoku.Client.Features.Dashboard;
using Tsundoku.Client.Features.Sync;
using Tsundoku.Client.Tests.Features.Sync;
using Tsundoku.Shared.Features.Orders;
using Tsundoku.Shared.Features.Series;
using Tsundoku.Shared.Features.Sync;
using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Client.Tests.Features.Dashboard;

/// <summary>
/// Tests the selection of the entries of the dashboard
/// </summary>
public sealed class DashboardOverviewTests
{
    #region Fields

    /// <summary>
    /// Current date of the collection, a Thursday
    /// </summary>
    private static readonly DateOnly _today = new(2026, 12, 17);

    /// <summary>
    /// Store holding the collection
    /// </summary>
    private readonly CollectionStore _store = new();

    /// <summary>
    /// Series of the volumes
    /// </summary>
    private readonly SeriesDto _series = SyncTestData.CreateSeries();

    /// <summary>
    /// Edition of the volumes
    /// </summary>
    private readonly EditionDto _edition;

    /// <summary>
    /// Order containing the items
    /// </summary>
    private readonly OrderDto _order = SyncTestData.CreateOrder();

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="DashboardOverviewTests"/> class
    /// </summary>
    public DashboardOverviewTests()
    {
        _edition = SyncTestData.CreateEdition(_series);
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// Gets every status of a volume
    /// </summary>
    /// <returns>The statuses</returns>
    public static TheoryData<VolumeStatus> GetStatuses()
    {
        return new TheoryData<VolumeStatus>(Enum.GetValues<VolumeStatus>());
    }

    /// <summary>
    /// The week starts on Monday and ends on Sunday, both included, on each of its days and across the turn of the year
    /// </summary>
    /// <param name="today">Current date</param>
    /// <param name="releaseDate">Release date of the volume</param>
    /// <param name="isListed">Whether the volume is listed</param>
    [Theory]
    [InlineData("2026-12-14", "2026-12-13", false)]
    [InlineData("2026-12-14", "2026-12-14", true)]
    [InlineData("2026-12-14", "2026-12-20", true)]
    [InlineData("2026-12-14", "2026-12-21", false)]
    [InlineData("2026-12-17", "2026-12-13", false)]
    [InlineData("2026-12-17", "2026-12-14", true)]
    [InlineData("2026-12-17", "2026-12-20", true)]
    [InlineData("2026-12-17", "2026-12-21", false)]
    [InlineData("2026-12-20", "2026-12-13", false)]
    [InlineData("2026-12-20", "2026-12-14", true)]
    [InlineData("2026-12-20", "2026-12-20", true)]
    [InlineData("2026-12-20", "2026-12-21", false)]
    [InlineData("2026-12-31", "2027-01-03", true)]
    [InlineData("2026-12-31", "2027-01-04", false)]
    public void ReleasesCoverWeekFromMondayToSunday(string today, string releaseDate, bool isListed)
    {
        Load(CreateVolume(1, ParseDate(releaseDate)));

        Assert.Equal(isListed, DashboardOverview.GetReleases(_store, ParseDate(today)).Count == 1);
    }

    /// <summary>
    /// Only volumes that are on their way are releases to wait for
    /// </summary>
    /// <param name="status">Status of the volume</param>
    [Theory]
    [MemberData(nameof(GetStatuses))]
    public void OnlyOrderedVolumesAreReleases(VolumeStatus status)
    {
        Load(CreateVolume(1, _today) with
                                     {
                                         Status = status
                                     });

        Assert.Equal(status == VolumeStatus.Ordered, DashboardOverview.GetReleases(_store, _today).Count == 1);
    }

    /// <summary>
    /// A volume without a release date is no release
    /// </summary>
    [Fact]
    public void VolumeWithoutReleaseDateIsNoRelease()
    {
        Load(CreateVolume(1, null));

        Assert.Empty(DashboardOverview.GetReleases(_store, _today));
    }

    /// <summary>
    /// The releases are sorted by date, then by the title of the series and then by number
    /// </summary>
    [Fact]
    public void ReleasesAreSorted()
    {
        var otherSeries = CreateOtherSeries();
        var otherEdition = SyncTestData.CreateEdition(otherSeries);
        var later = CreateVolume(1, _today.AddDays(1));
        var second = CreateVolume(10, _today);
        var first = CreateVolume(9, _today);
        var other = CreateVolume(11, _today) with
                                             {
                                                 EditionId = otherEdition.Id
                                             };

        Load(otherSeries, otherEdition, later, second, first, other);

        Assert.Equal([other.Id, first.Id, second.Id, later.Id], DashboardOverview.GetReleases(_store, _today).Select(volume => volume.Id));
    }

    /// <summary>
    /// A delivery is overdue from the day after the expected date
    /// </summary>
    /// <param name="daysUntilDelivery">Days until the expected date, or <see langword="null"/> if there is none</param>
    /// <param name="isListed">Whether the delivery is listed</param>
    [Theory]
    [InlineData(-1, true)]
    [InlineData(0, false)]
    [InlineData(1, false)]
    [InlineData(null, false)]
    public void DeliveryIsOverdueAfterExpectedDate(int? daysUntilDelivery, bool isListed)
    {
        var volume = CreateVolume(1, null);

        Load(volume, CreateItem(volume, daysUntilDelivery is { } days ? _today.AddDays(days) : null));

        Assert.Equal(isListed, DashboardOverview.GetOverdueDeliveries(_store, _today).Count == 1);
    }

    /// <summary>
    /// Nothing is expected anymore for a cancelled or delivered item
    /// </summary>
    [Fact]
    public void CancelledAndDeliveredItemsAreNotOverdue()
    {
        var volume = CreateVolume(1, null);

        Load(volume,
             CreateOverdueItem(volume) with
                                       {
                                           IsCancelled = true
                                       },
             CreateOverdueItem(volume) with
                                       {
                                           DeliveredAt = DateTimeOffset.UnixEpoch
                                       });

        Assert.Empty(DashboardOverview.GetOverdueDeliveries(_store, _today));
    }

    /// <summary>
    /// The second open item of a volume that was received once is not overdue
    /// </summary>
    [Fact]
    public void ReceivedVolumeIsNotOverdue()
    {
        var volume = CreateVolume(1, null) with
                                           {
                                               Status = VolumeStatus.Received
                                           };

        Load(volume,
             CreateOverdueItem(volume) with
                                       {
                                           DeliveredAt = DateTimeOffset.UnixEpoch
                                       },
             CreateOverdueItem(volume));

        Assert.Empty(DashboardOverview.GetOverdueDeliveries(_store, _today));
    }

    /// <summary>
    /// A manual status change leaves the item open, so its delivery is still overdue
    /// </summary>
    [Fact]
    public void OpenItemOfVolumeWithOtherStatusIsOverdue()
    {
        var volume = CreateVolume(1, null) with
                                           {
                                               Status = VolumeStatus.Wishlist
                                           };

        Load(volume, CreateOverdueItem(volume));

        Assert.Single(DashboardOverview.GetOverdueDeliveries(_store, _today));
    }

    /// <summary>
    /// A volume that is overdue in two orders is listed with each of them; with equal dates, the identifier of the item decides about the order
    /// </summary>
    /// <remarks>
    /// The identifiers are fixed, because generated ones are not ordered within a millisecond.
    /// </remarks>
    [Fact]
    public void EveryOverdueItemIsListed()
    {
        var volume = CreateVolume(1, null);
        var otherOrder = SyncTestData.CreateOrder();
        var item = CreateOverdueItem(volume) with
                                             {
                                                 Id = Guid.Parse("00000000-0000-7000-8000-000000000001")
                                             };
        var otherItem = CreateOverdueItem(volume) with
                                                  {
                                                      Id = Guid.Parse("00000000-0000-7000-8000-000000000002"),
                                                      OrderId = otherOrder.Id
                                                  };

        Load(volume, otherOrder, otherItem, item);

        Assert.Equal([(item, _order, volume), (otherItem, otherOrder, volume)], DashboardOverview.GetOverdueDeliveries(_store, _today));
    }

    /// <summary>
    /// An item whose order or volume does not exist cannot be shown
    /// </summary>
    [Fact]
    public void ItemWithoutOrderOrVolumeIsSkipped()
    {
        var volume = CreateVolume(1, null);

        Load(volume,
             CreateOverdueItem(volume) with
                                       {
                                           OrderId = Guid.CreateVersion7()
                                       },
             CreateOverdueItem(CreateVolume(2, null)));

        Assert.Empty(DashboardOverview.GetOverdueDeliveries(_store, _today));
    }

    /// <summary>
    /// The deliveries are sorted by the expected date, then by the title of the series and then by number
    /// </summary>
    [Fact]
    public void OverdueDeliveriesAreSorted()
    {
        var otherSeries = CreateOtherSeries();
        var otherEdition = SyncTestData.CreateEdition(otherSeries);
        var latest = CreateVolume(1, null);
        var second = CreateVolume(10, null);
        var first = CreateVolume(9, null);
        var other = CreateVolume(11, null) with
                                           {
                                               EditionId = otherEdition.Id
                                           };

        Load(otherSeries,
             otherEdition,
             latest,
             second,
             first,
             other,
             CreateItem(latest, _today.AddDays(-1)),
             CreateItem(second, _today.AddDays(-2)),
             CreateItem(first, _today.AddDays(-2)),
             CreateItem(other, _today.AddDays(-2)));

        Assert.Equal([other.Id, first.Id, second.Id, latest.Id], DashboardOverview.GetOverdueDeliveries(_store, _today).Select(delivery => delivery.Volume.Id));
    }

    /// <summary>
    /// Converts a date in ISO format
    /// </summary>
    /// <param name="date">Text</param>
    /// <returns>The date</returns>
    private static DateOnly ParseDate(string date)
    {
        return DateOnly.ParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Creates a series whose title precedes the one of the other volumes, but not in a comparison by character codes
    /// </summary>
    /// <returns>The series</returns>
    private static SeriesDto CreateOtherSeries()
    {
        return SyncTestData.CreateSeries(2) with
                                            {
                                                TitleRomaji = "another series"
                                            };
    }

    /// <summary>
    /// Creates an ordered volume
    /// </summary>
    /// <param name="number">Number</param>
    /// <param name="releaseDate">Release date</param>
    /// <returns>The volume</returns>
    private VolumeDto CreateVolume(decimal number, DateOnly? releaseDate)
    {
        return SyncTestData.CreateVolume(_edition, number) with
                                                           {
                                                               Status = VolumeStatus.Ordered,
                                                               ReleaseDate = releaseDate
                                                           };
    }

    /// <summary>
    /// Creates an open item
    /// </summary>
    /// <param name="volume">Ordered volume</param>
    /// <param name="expectedDeliveryDate">Expected delivery date</param>
    /// <returns>The item</returns>
    private OrderItemDto CreateItem(VolumeDto volume, DateOnly? expectedDeliveryDate)
    {
        return SyncTestData.CreateOrderItem(_order.Id, volume.Id) with
                                                                  {
                                                                      ExpectedDeliveryDate = expectedDeliveryDate
                                                                  };
    }

    /// <summary>
    /// Creates an open item that was expected yesterday
    /// </summary>
    /// <param name="volume">Ordered volume</param>
    /// <returns>The item</returns>
    private OrderItemDto CreateOverdueItem(VolumeDto volume)
    {
        return CreateItem(volume, _today.AddDays(-1));
    }

    /// <summary>
    /// Loads the series, its edition, the order and further entities
    /// </summary>
    /// <param name="entities">Further entities</param>
    private void Load(params SyncEntityDto[] entities)
    {
        _store.ApplyChanges(SyncTestData.CreateChanges(1, [_series, _edition, _order, .. entities]), []);
    }

    #endregion // Methods
}