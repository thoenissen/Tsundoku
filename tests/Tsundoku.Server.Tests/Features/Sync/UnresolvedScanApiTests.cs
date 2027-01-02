using Microsoft.EntityFrameworkCore;

using Tsundoku.Server.Tests.Infrastructure;
using Tsundoku.Shared.Features.Scan;
using Tsundoku.Shared.Features.Sync;

namespace Tsundoku.Server.Tests.Features.Sync;

/// <summary>
/// Tests storing, resolving and dismissing unresolved scans through the API
/// </summary>
[Trait("Category", "Integration")]
public sealed class UnresolvedScanApiTests : SyncApiTestBase
{
    #region Constants

    /// <summary>
    /// Scanned ISBN
    /// </summary>
    private const string Isbn = "9783551756367";

    #endregion // Constants

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="UnresolvedScanApiTests"/> class
    /// </summary>
    /// <param name="database">Fixture providing the database</param>
    public UnresolvedScanApiTests(PostgreSqlFixture database)
        : base(database)
    {
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// A scan is stored with the user who made it and resolved after the ISBN was assigned, and the change feed returns every step
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task ScanIsStoredAndResolved()
    {
        var volumeId = await CreateVolumeAsync();
        var create = SyncCommandFactory.CreateUnresolvedScan(Isbn);

        await ApplyAsync(create);

        var created = await GetChangesAsync();

        Assert.Equal(new UnresolvedScanDto
                     {
                         Id = create.EntityId,
                         Version = 1,
                         Isbn = Isbn,
                         ScannedAt = create.ScannedAt
                     },
                     Assert.Single(created.UnresolvedScans));
        Assert.Equal("Alice",
                     await UseContextAsync(context => context.UnresolvedScans
                                                             .Join(context.AppUsers, scan => scan.UserId, user => user.Id, (_, user) => user.DisplayName)
                                                             .SingleAsync(TestContext.Current.CancellationToken)));

        await ApplyAsync(SyncCommandFactory.UpdateVolume(volumeId, 1, isbn: Isbn), SyncCommandFactory.ResolveUnresolvedScan(create.EntityId, volumeId));

        var resolved = Assert.Single((await GetChangesAsync(created.Cursor)).UnresolvedScans);

        Assert.Equal((create.EntityId, 2, volumeId, false), (resolved.Id, resolved.Version, resolved.ResolvedVolumeId, resolved.IsDeleted));
    }

    /// <summary>
    /// A scan is dismissed by deleting it, and dismissing it again succeeds
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task ScanIsDismissed()
    {
        var create = SyncCommandFactory.CreateUnresolvedScan(Isbn);

        await ApplyAsync(create);
        await ApplyAsync(SyncCommandFactory.DismissUnresolvedScan(create.EntityId));
        await ApplyAsync(SyncCommandFactory.DismissUnresolvedScan(create.EntityId));

        var dismissed = Assert.Single((await GetChangesAsync()).UnresolvedScans);

        Assert.Equal((2, true, null), (dismissed.Version, dismissed.IsDeleted, dismissed.ResolvedVolumeId));
    }

    /// <summary>
    /// The time of a scan can have the offset of the device
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task TimeWithOffsetIsStored()
    {
        var scannedAt = new DateTimeOffset(2026, 12, 20, 9, 30, 0, TimeSpan.FromHours(1));

        await ApplyAsync(SyncCommandFactory.CreateUnresolvedScan(Isbn, scannedAt));

        // Two points in time are equal if they are the same instant, whatever their offsets are.
        Assert.Equal(scannedAt, Assert.Single((await GetChangesAsync()).UnresolvedScans).ScannedAt);
    }

    /// <summary>
    /// If the assignment of the ISBN is rejected, the command after it does not resolve the scan
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task ScanStaysOpenAfterRejectedAssignment()
    {
        var volumeId = await CreateVolumeAsync();
        var otherVolumeId = await CreateVolumeAsync(2, Isbn);
        var create = SyncCommandFactory.CreateUnresolvedScan(Isbn);

        await ApplyAsync(create);

        var results = await SendAsync(SyncCommandFactory.UpdateVolume(volumeId, 1, isbn: Isbn), SyncCommandFactory.ResolveUnresolvedScan(create.EntityId, volumeId));

        AssertRejected(SyncCommandError.DuplicateIsbn, results[0]);
        AssertRejected(SyncCommandError.IsbnMismatch, results[1]);
        Assert.Null(Assert.Single((await GetChangesAsync()).UnresolvedScans).ResolvedVolumeId);

        await ApplyAsync(SyncCommandFactory.ResolveUnresolvedScan(create.EntityId, otherVolumeId));
    }

    /// <summary>
    /// Every user can resolve and dismiss the scans of the others
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task OtherUserResolvesAndDismisses()
    {
        using (var otherHttpClient = await CreateSignedInClientAsync("Bob"))
        {
            var other = new SyncTestClient(otherHttpClient);
            var volumeId = await CreateVolumeAsync(1, Isbn);
            var resolved = SyncCommandFactory.CreateUnresolvedScan(Isbn);
            var dismissed = SyncCommandFactory.CreateUnresolvedScan("9783753945811");

            await ApplyAsync(resolved, dismissed);

            Assert.True(await other.SyncService.PullAsync());
            Assert.Equal(2, other.Store.GetUnresolvedScans().Count);

            var results = (await other.Dispatcher.DispatchAsync([SyncCommandFactory.ResolveUnresolvedScan(resolved.EntityId, volumeId), SyncCommandFactory.DismissUnresolvedScan(dismissed.EntityId)])).Results;

            Assert.NotNull(results);
            Assert.All(results, result => Assert.Equal(SyncCommandStatus.Applied, result.Status));
            Assert.Empty(other.Store.GetUnresolvedScans());
        }
    }

    /// <summary>
    /// The identifier of a scan is used once, and two scans can have the same ISBN
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task UsedIdentifierIsRejected()
    {
        var create = SyncCommandFactory.CreateUnresolvedScan(Isbn);

        await ApplyAsync(create, SyncCommandFactory.CreateUnresolvedScan(Isbn));

        var repetition = create with
                                {
                                    CommandId = Guid.CreateVersion7()
                                };

        AssertRejected(SyncCommandError.AlreadyExists, Assert.Single(await SendAsync(repetition)));

        await ApplyAsync(SyncCommandFactory.DismissUnresolvedScan(create.EntityId));

        AssertRejected(SyncCommandError.AlreadyExists, Assert.Single(await SendAsync(repetition)));
    }

    /// <summary>
    /// A missing or deleted scan or volume resolves nothing, and a missing scan cannot be dismissed
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task UnavailableEntitiesAreRejected()
    {
        var volumeId = await CreateVolumeAsync(1, Isbn);
        var deletedVolumeId = await CreateVolumeAsync(2);
        var open = SyncCommandFactory.CreateUnresolvedScan(Isbn);
        var dismissed = SyncCommandFactory.CreateUnresolvedScan(Isbn);

        await ApplyAsync(open, dismissed, SyncCommandFactory.DismissUnresolvedScan(dismissed.EntityId), SyncCommandFactory.DeleteVolume(deletedVolumeId));

        var results = await SendAsync(SyncCommandFactory.ResolveUnresolvedScan(Guid.CreateVersion7(), volumeId),
                                      SyncCommandFactory.ResolveUnresolvedScan(dismissed.EntityId, volumeId),
                                      SyncCommandFactory.ResolveUnresolvedScan(open.EntityId, Guid.CreateVersion7()),
                                      SyncCommandFactory.ResolveUnresolvedScan(open.EntityId, deletedVolumeId),
                                      SyncCommandFactory.DismissUnresolvedScan(Guid.CreateVersion7()));

        AssertRejected(SyncCommandError.NotFound, results[0]);
        AssertRejected(SyncCommandError.Deleted, results[1]);
        AssertRejected(SyncCommandError.NotFound, results[2]);
        AssertRejected(SyncCommandError.Deleted, results[3]);
        AssertRejected(SyncCommandError.NotFound, results[4]);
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
    /// Creates a volume with a series and an edition of its own
    /// </summary>
    /// <param name="aniListMediaId">Identifier of the medium on AniList</param>
    /// <param name="isbn">ISBN</param>
    /// <returns>The identifier of the volume</returns>
    private async Task<Guid> CreateVolumeAsync(int aniListMediaId = 1, string? isbn = null)
    {
        var series = SyncCommandFactory.CreateSeries(aniListMediaId);
        var edition = SyncCommandFactory.CreateEdition(series.EntityId);
        var volume = SyncCommandFactory.CreateVolume(edition.EntityId, isbn: isbn);

        await ApplyAsync(series, edition, volume);

        return volume.EntityId;
    }

    #endregion // Methods
}