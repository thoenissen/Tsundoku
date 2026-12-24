using Tsundoku.Client.Features.Series;
using Tsundoku.Client.Features.Sync;
using Tsundoku.Client.Tests.Features.Sync;
using Tsundoku.Shared.Features.Series;
using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Client.Tests.Features.Series;

/// <summary>
/// Tests the aggregation of the collection for the overview
/// </summary>
public sealed class SeriesOverviewTests
{
    #region Fields

    /// <summary>
    /// Store the overview is created from
    /// </summary>
    private readonly CollectionStore _store = new();

    #endregion // Fields

    #region Methods

    /// <summary>
    /// The volumes of all editions of a language are added up, and every status is counted correctly
    /// </summary>
    [Fact]
    public void VolumesAreCountedPerLanguage()
    {
        var series = SyncTestData.CreateSeries();
        var german = SyncTestData.CreateEdition(series);
        var germanSpecial = SyncTestData.CreateEdition(series) with
                                                               {
                                                                   IsSpecialEdition = true
                                                               };
        var english = SyncTestData.CreateEdition(series) with
                                                         {
                                                             Language = EditionLanguage.En
                                                         };

        _store.ApplyChanges(SyncTestData.CreateChanges(1,
                                                       series,
                                                       english,
                                                       german,
                                                       germanSpecial,
                                                       CreateVolume(german, VolumeStatus.NotOwned),
                                                       CreateVolume(german, VolumeStatus.Wishlist),
                                                       CreateVolume(germanSpecial, VolumeStatus.Ordered),
                                                       CreateVolume(germanSpecial, VolumeStatus.Received),
                                                       CreateVolume(english, VolumeStatus.Received)),
                            []);

        var entry = Assert.Single(SeriesOverview.Create(_store));

        Assert.Equal(series, entry.Series);
        Assert.Equal([
                         new SeriesLanguageVolumes
                         {
                             Language = EditionLanguage.De,
                             Received = 1,
                             Missing = 2,
                             Total = 4,
                             WithOpenOrder = 0
                         },
                         new SeriesLanguageVolumes
                         {
                             Language = EditionLanguage.En,
                             Received = 1,
                             Missing = 0,
                             Total = 1,
                             WithOpenOrder = 0
                         }
                     ],
                     entry.Languages);
    }

    /// <summary>
    /// A volume counts once if at least one of its order items is neither cancelled nor delivered
    /// </summary>
    [Fact]
    public void VolumesWithOpenOrderAreCounted()
    {
        var series = SyncTestData.CreateSeries();
        var german = SyncTestData.CreateEdition(series);
        var english = SyncTestData.CreateEdition(series) with
                                                         {
                                                             Language = EditionLanguage.En
                                                         };
        var orderedTwice = CreateVolume(german, VolumeStatus.Ordered);
        var cancelled = CreateVolume(german, VolumeStatus.Wishlist);
        var delivered = CreateVolume(german, VolumeStatus.Received);
        var orderedAgain = CreateVolume(english, VolumeStatus.Ordered);
        var order = SyncTestData.CreateOrder();
        var otherOrder = SyncTestData.CreateOrder();

        _store.ApplyChanges(SyncTestData.CreateChanges(1,
                                                       series,
                                                       german,
                                                       english,
                                                       orderedTwice,
                                                       cancelled,
                                                       delivered,
                                                       orderedAgain,
                                                       order,
                                                       otherOrder,
                                                       SyncTestData.CreateOrderItem(order.Id, orderedTwice.Id),
                                                       SyncTestData.CreateOrderItem(otherOrder.Id, orderedTwice.Id),
                                                       SyncTestData.CreateOrderItem(order.Id, cancelled.Id) with
                                                                                                            {
                                                                                                                IsCancelled = true
                                                                                                            },
                                                       SyncTestData.CreateOrderItem(order.Id, delivered.Id) with
                                                                                                            {
                                                                                                                DeliveredAt = DateTimeOffset.UnixEpoch
                                                                                                            },
                                                       SyncTestData.CreateOrderItem(order.Id, orderedAgain.Id) with
                                                                                                               {
                                                                                                                   IsCancelled = true
                                                                                                               },
                                                       SyncTestData.CreateOrderItem(otherOrder.Id, orderedAgain.Id)),
                            []);

        var entry = Assert.Single(SeriesOverview.Create(_store));

        Assert.Equal([(EditionLanguage.De, 1), (EditionLanguage.En, 1)], entry.Languages.Select(volumes => (volumes.Language, volumes.WithOpenOrder)));
    }

    /// <summary>
    /// The language of an edition without volumes is listed
    /// </summary>
    [Fact]
    public void EditionWithoutVolumesIsListed()
    {
        var series = SyncTestData.CreateSeries();

        _store.ApplyChanges(SyncTestData.CreateChanges(1, series, SyncTestData.CreateEdition(series)), []);

        var entry = Assert.Single(SeriesOverview.Create(_store));

        Assert.Equal([
                         new SeriesLanguageVolumes
                         {
                             Language = EditionLanguage.De,
                             Received = 0,
                             Missing = 0,
                             Total = 0,
                             WithOpenOrder = 0
                         }
                     ],
                     entry.Languages);
    }

    /// <summary>
    /// A series without an edition is listed without languages
    /// </summary>
    [Fact]
    public void SeriesWithoutEditionIsListed()
    {
        var series = SyncTestData.CreateSeries();

        _store.ApplyChanges(SyncTestData.CreateChanges(1, series), []);

        var entry = Assert.Single(SeriesOverview.Create(_store));

        Assert.Equal(series, entry.Series);
        Assert.Empty(entry.Languages);
    }

    /// <summary>
    /// Deleted series, editions, volumes and order items are not part of the overview
    /// </summary>
    [Fact]
    public void DeletedEntitiesAreIgnored()
    {
        var series = SyncTestData.CreateSeries();
        var edition = SyncTestData.CreateEdition(series);
        var deletedSeries = SyncTestData.CreateSeries(2) with
                                                         {
                                                             IsDeleted = true
                                                         };
        var deletedEdition = SyncTestData.CreateEdition(series) with
                                                                {
                                                                    IsDeleted = true,
                                                                    Language = EditionLanguage.En
                                                                };
        var volume = CreateVolume(edition, VolumeStatus.Received);
        var deletedVolume = SyncTestData.CreateVolume(edition) with
                                                               {
                                                                   IsDeleted = true
                                                               };
        var order = SyncTestData.CreateOrder();
        var deletedItem = SyncTestData.CreateOrderItem(order.Id, volume.Id) with
                                                                            {
                                                                                IsDeleted = true
                                                                            };

        _store.ApplyChanges(SyncTestData.CreateChanges(1,
                                                       series,
                                                       edition,
                                                       volume,
                                                       deletedSeries,
                                                       deletedEdition,
                                                       deletedVolume,
                                                       order,
                                                       deletedItem,
                                                       SyncTestData.CreateOrderItem(order.Id, deletedVolume.Id)),
                            []);

        var entry = Assert.Single(SeriesOverview.Create(_store));
        var volumes = Assert.Single(entry.Languages);

        Assert.Equal(series, entry.Series);
        Assert.Equal(EditionLanguage.De, volumes.Language);
        Assert.Equal(1, volumes.Total);
        Assert.Equal(0, volumes.Missing);
        Assert.Equal(0, volumes.WithOpenOrder);
    }

    /// <summary>
    /// Series are sorted by their title regardless of the case
    /// </summary>
    [Fact]
    public void SeriesAreSortedByTitle()
    {
        var titles = new[] { "B", "a", "c" };
        var series = titles.Select((title, index) => SyncTestData.CreateSeries(index + 1) with
                                                                                          {
                                                                                              TitleRomaji = title
                                                                                          })
                           .ToArray();

        _store.ApplyChanges(SyncTestData.CreateChanges(1, series), []);

        Assert.Equal(["a", "B", "c"], SeriesOverview.Create(_store).Select(entry => entry.Series.TitleRomaji));
    }

    /// <summary>
    /// Creates a volume with a status
    /// </summary>
    /// <param name="edition">Edition the volume belongs to</param>
    /// <param name="status">Status of the volume</param>
    /// <returns>The volume</returns>
    private static VolumeDto CreateVolume(EditionDto edition, VolumeStatus status)
    {
        return SyncTestData.CreateVolume(edition) with
                                                  {
                                                      Status = status
                                                  };
    }

    #endregion // Methods
}