using System.Net.Http.Json;

using Tsundoku.Server.Tests.Infrastructure;
using Tsundoku.Shared.Features.Account;
using Tsundoku.Shared.Features.Progress;
using Tsundoku.Shared.Features.Series;
using Tsundoku.Shared.Features.Sync;
using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Server.Tests.Features.Sync;

/// <summary>
/// Tests setting the read state of a volume manually through the API
/// </summary>
[Trait("Category", "Integration")]
public sealed class VolumeReadOverrideApiTests : SyncApiTestBase
{
    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="VolumeReadOverrideApiTests"/> class
    /// </summary>
    /// <param name="database">Fixture providing the database</param>
    public VolumeReadOverrideApiTests(PostgreSqlFixture database)
        : base(database)
    {
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// A manual read state is created, changed, removed and set again, and the change feed returns every step
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task OverrideIsSetChangedAndRemoved()
    {
        var userId = await GetUserIdAsync(Client);
        var volumeId = (await CreateVolumesAsync())[0];
        var create = SyncCommandFactory.SetReadOverride(userId, volumeId, true);

        await ApplyAsync(create);

        var created = await GetChangesAsync();

        Assert.Equal(new VolumeReadOverrideDto
                     {
                         Id = create.EntityId,
                         Version = 1,
                         UserId = userId,
                         VolumeId = volumeId,
                         IsRead = true
                     },
                     Assert.Single(created.VolumeReadOverrides));

        await ApplyAsync(SyncCommandFactory.SetReadOverride(userId, volumeId, false, create.EntityId, 1));

        var changed = await GetChangesAsync(created.Cursor);

        Assert.True(changed.Cursor > created.Cursor);
        Assert.Equal((create.EntityId, 2, false), (Assert.Single(changed.VolumeReadOverrides).Id, changed.VolumeReadOverrides[0].Version, changed.VolumeReadOverrides[0].IsRead));
        Assert.Empty(changed.Volumes);

        await ApplyAsync(SyncCommandFactory.SetReadOverride(userId, volumeId, null, create.EntityId, 2));

        var removed = await GetChangesAsync(changed.Cursor);

        Assert.Equal((create.EntityId, 3, true), (Assert.Single(removed.VolumeReadOverrides).Id, removed.VolumeReadOverrides[0].Version, removed.VolumeReadOverrides[0].IsDeleted));

        var again = SyncCommandFactory.SetReadOverride(userId, volumeId, true);

        await ApplyAsync(again);

        var recreated = await GetChangesAsync(removed.Cursor);

        Assert.Equal((again.EntityId, 1, false), (Assert.Single(recreated.VolumeReadOverrides).Id, recreated.VolumeReadOverrides[0].Version, recreated.VolumeReadOverrides[0].IsDeleted));
    }

    /// <summary>
    /// Removing a manual read state that does not exist succeeds without a change
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task RemovingMissingOverrideChangesNothing()
    {
        var userId = await GetUserIdAsync(Client);
        var volumeId = (await CreateVolumesAsync())[0];

        await ApplyAsync(SyncCommandFactory.SetReadOverride(userId, volumeId, null));

        Assert.Empty((await GetChangesAsync()).VolumeReadOverrides);
    }

    /// <summary>
    /// Two users set the read state of the same volume independently
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task UsersHaveOwnOverrides()
    {
        using (var otherHttpClient = await CreateSignedInClientAsync("Bob"))
        {
            var userId = await GetUserIdAsync(Client);
            var otherUserId = await GetUserIdAsync(otherHttpClient);
            var volumeId = (await CreateVolumesAsync())[0];
            var other = new SyncTestClient(otherHttpClient);

            await ApplyAsync(SyncCommandFactory.SetReadOverride(userId, volumeId, true));

            var results = (await other.Dispatcher.DispatchAsync([SyncCommandFactory.SetReadOverride(otherUserId, volumeId, false)])).Results;

            Assert.NotNull(results);
            Assert.Equal(SyncCommandStatus.Applied, Assert.Single(results).Status);
            Assert.Equal(new[] { (userId, true), (otherUserId, false) }.Order(),
                         (await GetChangesAsync()).VolumeReadOverrides.Select(entry => (entry.UserId, entry.IsRead)).Order());
        }
    }

    /// <summary>
    /// Nobody can set, change or remove the read state of another user
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task OverrideOfOtherUserIsRejected()
    {
        using (var otherHttpClient = await CreateSignedInClientAsync("Bob"))
        {
            var otherUserId = await GetUserIdAsync(otherHttpClient);
            var volumes = await CreateVolumesAsync();
            var other = new SyncTestClient(otherHttpClient);
            var existing = SyncCommandFactory.SetReadOverride(otherUserId, volumes[0], true);

            Assert.NotNull(await other.Dispatcher.DispatchAsync([existing]));

            var before = await GetChangesAsync();
            var results = await SendAsync(SyncCommandFactory.SetReadOverride(otherUserId, volumes[1], true),
                                          SyncCommandFactory.SetReadOverride(otherUserId, volumes[0], false, existing.EntityId, 1),
                                          SyncCommandFactory.SetReadOverride(otherUserId, volumes[0], null, existing.EntityId, 1),
                                          SyncCommandFactory.SetReadOverride(Guid.CreateVersion7(), volumes[0], true));

            Assert.All(results, result => AssertRejected(SyncCommandError.Invalid, result));

            var after = await GetChangesAsync();

            Assert.Equal(before.Cursor, after.Cursor);
            Assert.Equal((existing.EntityId, true), (Assert.Single(after.VolumeReadOverrides).Id, after.VolumeReadOverrides[0].IsRead));
        }
    }

    /// <summary>
    /// If a second device of a user creates a read state without knowing the first one, it changes the first one, which is a conflict
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task SecondDeviceChangesExistingOverride()
    {
        var userId = await GetUserIdAsync(Client);
        var volumeId = (await CreateVolumesAsync())[0];
        var first = SyncCommandFactory.SetReadOverride(userId, volumeId, true);

        await ApplyAsync(first);

        var result = Assert.Single(await SendAsync(SyncCommandFactory.SetReadOverride(userId, volumeId, false)));
        var stored = Assert.Single((await GetChangesAsync()).VolumeReadOverrides);

        Assert.Equal((SyncCommandStatus.Conflict, null), (result.Status, result.Error));
        Assert.Equal((first.EntityId, 2, false, false), (stored.Id, stored.Version, stored.IsRead, stored.IsDeleted));
    }

    /// <summary>
    /// A removal stands: a change that refers to the removed read state is rejected. The identifier of another existing one is rejected as well
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task UsedIdentifierIsRejected()
    {
        var userId = await GetUserIdAsync(Client);
        var volumes = await CreateVolumesAsync();
        var removed = SyncCommandFactory.SetReadOverride(userId, volumes[0], true);
        var existing = SyncCommandFactory.SetReadOverride(userId, volumes[1], true);

        await ApplyAsync(removed, SyncCommandFactory.SetReadOverride(userId, volumes[0], null, removed.EntityId, 1), existing);

        var results = await SendAsync(SyncCommandFactory.SetReadOverride(userId, volumes[0], false, removed.EntityId, 1),
                                      SyncCommandFactory.SetReadOverride(userId, volumes[0], false, existing.EntityId, 1));

        AssertRejected(SyncCommandError.Deleted, results[0]);
        AssertRejected(SyncCommandError.AlreadyExists, results[1]);

        Assert.Equal(existing.EntityId, Assert.Single((await GetChangesAsync()).VolumeReadOverrides, entry => entry.IsDeleted == false).Id);
    }

    /// <summary>
    /// The read state of a deleted or unknown volume cannot be set
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task UnavailableVolumeIsRejected()
    {
        var userId = await GetUserIdAsync(Client);
        var volumeId = (await CreateVolumesAsync())[0];

        await ApplyAsync(SyncCommandFactory.DeleteVolume(volumeId));

        var results = await SendAsync(SyncCommandFactory.SetReadOverride(userId, volumeId, true),
                                      SyncCommandFactory.SetReadOverride(userId, Guid.CreateVersion7(), true));

        AssertRejected(SyncCommandError.Deleted, results[0]);
        AssertRejected(SyncCommandError.NotFound, results[1]);

        Assert.Empty((await GetChangesAsync()).VolumeReadOverrides);
    }

    /// <summary>
    /// Deleting a volume, alone or with its edition or series, deletes the manual read states for it, but not the ones for other volumes
    /// </summary>
    /// <param name="type">Type of the deleting command</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(nameof(DeleteVolumeCommand))]
    [InlineData(nameof(DeleteEditionCommand))]
    [InlineData(nameof(DeleteSeriesCommand))]
    public async Task DeletingVolumeDeletesOverride(string type)
    {
        var userId = await GetUserIdAsync(Client);
        var volumeId = (await CreateVolumesAsync())[0];
        var otherVolumeId = (await CreateVolumesAsync(2))[0];
        var deleted = SyncCommandFactory.SetReadOverride(userId, volumeId, true);
        var other = SyncCommandFactory.SetReadOverride(userId, otherVolumeId, true);

        await ApplyAsync(deleted, other);

        var before = await GetChangesAsync();
        var editionId = before.Volumes.Single(volume => volume.Id == volumeId).EditionId;
        var seriesId = before.Editions.Single(edition => edition.Id == editionId).SeriesId;

        await ApplyAsync(type switch
                         {
                             nameof(DeleteVolumeCommand) => SyncCommandFactory.DeleteVolume(volumeId),
                             nameof(DeleteEditionCommand) => SyncCommandFactory.DeleteEdition(editionId),
                             _ => SyncCommandFactory.DeleteSeries(seriesId)
                         });

        var change = Assert.Single((await GetChangesAsync(before.Cursor)).VolumeReadOverrides);

        Assert.Equal((deleted.EntityId, 2, true), (change.Id, change.Version, change.IsDeleted));
    }

    /// <summary>
    /// Asserts that a command was rejected
    /// </summary>
    /// <param name="error">Expected reason</param>
    /// <param name="result">Result of the command</param>
    private static void AssertRejected(SyncCommandError error, SyncCommandResult result)
    {
        Assert.Equal((SyncCommandStatus.Rejected, error), (result.Status, result.Error));
    }

    /// <summary>
    /// Gets the identifier of a signed-in user
    /// </summary>
    /// <param name="client">Client of the user</param>
    /// <returns>The identifier</returns>
    private static async Task<Guid> GetUserIdAsync(HttpClient client)
    {
        var user = await client.GetFromJsonAsync<CurrentUserResponse>("/api/account/me", TestContext.Current.CancellationToken);

        Assert.NotNull(user);

        return user.Id;
    }

    /// <summary>
    /// Creates a series with an edition and two volumes
    /// </summary>
    /// <param name="aniListMediaId">Identifier of the medium on AniList</param>
    /// <returns>The identifiers of the volumes</returns>
    private async Task<IReadOnlyList<Guid>> CreateVolumesAsync(int aniListMediaId = 1)
    {
        var series = SyncCommandFactory.CreateSeries(aniListMediaId);
        var edition = SyncCommandFactory.CreateEdition(series.EntityId);
        var first = SyncCommandFactory.CreateVolume(edition.EntityId);
        var second = SyncCommandFactory.CreateVolume(edition.EntityId, 2);

        await ApplyAsync(series, edition, first, second);

        return [first.EntityId, second.EntityId];
    }

    #endregion // Methods
}