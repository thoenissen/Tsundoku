using Tsundoku.Client.Features.Scan;
using Tsundoku.Client.Features.Sync;
using Tsundoku.Client.Tests.Features.Sync;
using Tsundoku.Shared.Features.Series;
using Tsundoku.Shared.Features.Sync;
using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Client.Tests.Features.Scan;

/// <summary>
/// Tests the selection of the missing volumes of a series
/// </summary>
public sealed class MissingVolumesTests
{
    #region Fields

    /// <summary>
    /// Store holding the collection
    /// </summary>
    private readonly CollectionStore _store = new();

    /// <summary>
    /// Series of the scanned volume
    /// </summary>
    private readonly SeriesDto _series = SyncTestData.CreateSeries();

    /// <summary>
    /// Edition that was created first
    /// </summary>
    private readonly EditionDto _firstEdition;

    /// <summary>
    /// Edition that was created later
    /// </summary>
    private readonly EditionDto _secondEdition;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="MissingVolumesTests"/> class
    /// </summary>
    public MissingVolumesTests()
    {
        _firstEdition = SyncTestData.CreateEdition(_series) with
                                                            {
                                                                Id = Guid.CreateVersion7(DateTimeOffset.UnixEpoch)
                                                            };
        _secondEdition = SyncTestData.CreateEdition(_series);
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// Only volumes that are neither received nor ordered are missing, whichever of them was scanned, and they are sorted by their number
    /// </summary>
    [Fact]
    public void OnlyMissingVolumesAreReturnedByNumber()
    {
        var wishlist = CreateVolume(_firstEdition, 10, VolumeStatus.Wishlist);
        var notOwned = CreateVolume(_firstEdition, 2.5m, VolumeStatus.NotOwned);

        Load(wishlist,
             notOwned,
             CreateVolume(_firstEdition, 1, VolumeStatus.Received),
             CreateVolume(_firstEdition, 3, VolumeStatus.Ordered),
             CreateVolume(_firstEdition, 4, VolumeStatus.NotOwned) with
                                                                   {
                                                                       IsDeleted = true
                                                                   });

        var (edition, volumes) = Assert.Single(MissingVolumes.Create(_store, _firstEdition));

        Assert.Equal(_firstEdition, edition);
        Assert.Equal([notOwned, wishlist], volumes);
    }

    /// <summary>
    /// The edition of the scanned volume comes first, also if it was created later
    /// </summary>
    /// <param name="isFirstScanned">Whether a volume of the edition created first was scanned</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ScannedEditionComesFirst(bool isFirstScanned)
    {
        Load(CreateVolume(_firstEdition, 1, VolumeStatus.NotOwned), CreateVolume(_secondEdition, 1, VolumeStatus.NotOwned));

        var (scanned, other) = isFirstScanned
                                   ? (_firstEdition, _secondEdition)
                                   : (_secondEdition, _firstEdition);

        Assert.Equal([scanned, other], MissingVolumes.Create(_store, scanned).Select(entry => entry.Edition));
    }

    /// <summary>
    /// Editions without a missing volume and other series are left out, also the scanned edition
    /// </summary>
    [Fact]
    public void CompleteEditionsAndOtherSeriesAreLeftOut()
    {
        var otherSeries = SyncTestData.CreateSeries(2);
        var otherEdition = SyncTestData.CreateEdition(otherSeries);

        Load(otherSeries,
             otherEdition,
             CreateVolume(otherEdition, 1, VolumeStatus.NotOwned),
             CreateVolume(_firstEdition, 1, VolumeStatus.Received),
             CreateVolume(_secondEdition, 1, VolumeStatus.NotOwned));

        Assert.Equal([_secondEdition], MissingVolumes.Create(_store, _firstEdition).Select(entry => entry.Edition));
    }

    /// <summary>
    /// Creates a volume
    /// </summary>
    /// <param name="edition">Edition</param>
    /// <param name="number">Number</param>
    /// <param name="status">Status</param>
    /// <returns>The volume</returns>
    private static VolumeDto CreateVolume(EditionDto edition, decimal number, VolumeStatus status)
    {
        return SyncTestData.CreateVolume(edition, number) with
                                                          {
                                                              Status = status
                                                          };
    }

    /// <summary>
    /// Loads the series with both editions and further entities
    /// </summary>
    /// <param name="entities">Further entities</param>
    private void Load(params SyncEntityDto[] entities)
    {
        _store.ApplyChanges(SyncTestData.CreateChanges(1, [_series, _firstEdition, _secondEdition, .. entities]), []);
    }

    #endregion // Methods
}