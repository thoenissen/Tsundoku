using Tsundoku.Server.Tests.Infrastructure;
using Tsundoku.Shared.Features.Sync;
using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Server.Tests.Features.Sync;

/// <summary>
/// Tests the data layer of two clients against the server
/// </summary>
[Trait("Category", "Integration")]
public sealed class ClientSynchronizationTests : SyncApiTestBase
{
    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="ClientSynchronizationTests"/> class
    /// </summary>
    /// <param name="database">Fixture providing the database</param>
    public ClientSynchronizationTests(PostgreSqlFixture database)
        : base(database)
    {
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// The changes of one client are visible to another user after a pull
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task SecondClientSeesChangesAfterPull()
    {
        using (var otherHttpClient = await CreateSignedInClientAsync("Bob"))
        {
            var first = new SyncTestClient(Client);
            var second = new SyncTestClient(otherHttpClient);

            Assert.True(await second.SyncService.PullAsync());
            Assert.Empty(second.Store.GetSeries());

            var series = SyncCommandFactory.CreateSeries();
            var edition = SyncCommandFactory.CreateEdition(series.EntityId);
            var volume = SyncCommandFactory.CreateVolume(edition.EntityId);
            var deletedVolume = SyncCommandFactory.CreateVolume(edition.EntityId, 2);

            await DispatchAsync(first, series, edition, volume, deletedVolume);

            Assert.True(await second.SyncService.PullAsync());
            Assert.Equal(2, second.Store.GetVolumes(edition.EntityId).Count);

            await DispatchAsync(first,
                                SyncCommandFactory.SetStatus(volume.EntityId, 1, VolumeStatus.Received),
                                SyncCommandFactory.DeleteVolume(deletedVolume.EntityId));

            Assert.Equal(2, second.Store.GetVolumes(edition.EntityId).Count);
            Assert.True(await second.SyncService.PullAsync());

            var seenSeries = Assert.Single(second.Store.GetSeries());
            var seenEdition = Assert.Single(second.Store.GetEditions(series.EntityId));
            var seenVolume = Assert.Single(second.Store.GetVolumes(edition.EntityId));

            Assert.Equal(series.EntityId, seenSeries.Id);
            Assert.Equal(edition.EntityId, seenEdition.Id);
            Assert.Equal((volume.EntityId, VolumeStatus.Received), (seenVolume.Id, seenVolume.Status));
            Assert.NotNull(seenVolume.ReceivedAt);

            Assert.Equal(first.Store.GetSeries(), second.Store.GetSeries());
            Assert.Equal(first.Store.GetEditions(series.EntityId), second.Store.GetEditions(series.EntityId));
            Assert.Equal(first.Store.GetVolumes(edition.EntityId), second.Store.GetVolumes(edition.EntityId));
        }
    }

    /// <summary>
    /// A volume deleted by one client disappears from another client that tries to change it
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task ChangeOfVolumeDeletedByOtherClientIsUndone()
    {
        using (var otherHttpClient = await CreateSignedInClientAsync("Bob"))
        {
            var first = new SyncTestClient(Client);
            var second = new SyncTestClient(otherHttpClient);
            var series = SyncCommandFactory.CreateSeries();
            var edition = SyncCommandFactory.CreateEdition(series.EntityId);
            var volume = SyncCommandFactory.CreateVolume(edition.EntityId);

            await DispatchAsync(first, series, edition, volume);

            Assert.True(await second.SyncService.PullAsync());

            await DispatchAsync(first, SyncCommandFactory.DeleteVolume(volume.EntityId));

            Assert.NotNull(second.Store.FindVolume(volume.EntityId));

            var results = await second.Dispatcher.DispatchAsync([SyncCommandFactory.SetStatus(volume.EntityId, 1, VolumeStatus.Received)]);

            Assert.NotNull(results);

            var result = Assert.Single(results);

            Assert.Equal((SyncCommandStatus.Rejected, SyncCommandError.Deleted), (result.Status, result.Error));
            Assert.Null(second.Store.FindVolume(volume.EntityId));
            Assert.NotNull(second.Store.FindEdition(edition.EntityId));
        }
    }

    /// <summary>
    /// Dispatches commands and asserts that all of them are applied without a conflict
    /// </summary>
    /// <param name="client">Client</param>
    /// <param name="commands">Commands</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private static async Task DispatchAsync(SyncTestClient client, params SyncCommand[] commands)
    {
        var results = await client.Dispatcher.DispatchAsync(commands);

        Assert.NotNull(results);
        Assert.All(results, result => Assert.Equal(SyncCommandStatus.Applied, result.Status));
    }

    #endregion // Methods
}