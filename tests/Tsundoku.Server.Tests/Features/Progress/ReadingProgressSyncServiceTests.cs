using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Tsundoku.Server.Features.AniList;
using Tsundoku.Server.Features.Progress;
using Tsundoku.Server.Tests.Features.AniList;
using Tsundoku.Server.Tests.Infrastructure;
using Tsundoku.Shared.Features.Progress;

namespace Tsundoku.Server.Tests.Features.Progress;

/// <summary>
/// Tests synchronizing the reading progress of a user
/// </summary>
[Trait("Category", "Integration")]
public sealed class ReadingProgressSyncServiceTests : ReadingProgressTestBase
{
    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="ReadingProgressSyncServiceTests"/> class
    /// </summary>
    /// <param name="database">Fixture providing the database</param>
    public ReadingProgressSyncServiceTests(PostgreSqlFixture database)
        : base(database)
    {
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// Only the progress for media of the collection is stored, not counting deleted series
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task ProgressOfCollectionIsStored()
    {
        await CreateSeriesAsync(1, 2, 3);
        await DeleteSeriesAsync(2);

        var userId = await CreateLinkedUserAsync();

        Server.RespondList(FakeAniListServer.CreateListEntry(1, 2, 14, "PAUSED"), FakeAniListServer.CreateListEntry(2), FakeAniListServer.CreateListEntry(4));

        Assert.Equal(ReadingProgressSyncStatus.Synchronized, await SyncAsync(userId));

        var progress = Assert.Single(await GetProgressAsync(userId));

        Assert.Equal((1, 2, 14, ReadingListStatus.Paused), (progress.AniListMediaId, progress.ProgressVolumes, progress.ProgressChapters, progress.ListStatus));
        Assert.Equal((1, Clock.GetUtcNow(), null), (progress.Version, progress.SyncedAt, progress.UpdatedBy));
        Assert.Equal("Bearer token-7", Assert.Single(Server.Requests).Headers?["Authorization"].ToString());
    }

    /// <summary>
    /// Progress that has changed on AniList is updated
    /// </summary>
    /// <param name="volumes">New number of volumes</param>
    /// <param name="chapters">New number of chapters</param>
    /// <param name="status">New status at AniList</param>
    /// <param name="expectedStatus">New status</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(2, 10, "CURRENT", ReadingListStatus.Current)]
    [InlineData(1, 11, "CURRENT", ReadingListStatus.Current)]
    [InlineData(1, 10, "COMPLETED", ReadingListStatus.Completed)]
    public async Task ChangedProgressIsStored(int volumes, int chapters, string status, ReadingListStatus expectedStatus)
    {
        await CreateSeriesAsync(1);

        var userId = await CreateLinkedUserAsync();

        Server.RespondList(FakeAniListServer.CreateListEntry(1));
        Server.RespondList(FakeAniListServer.CreateListEntry(1, volumes, chapters, status));

        await SyncAsync(userId);

        var before = Assert.Single(await GetProgressAsync(userId));

        Clock.AdvanceSeconds(3600);

        await SyncAsync(userId);

        var after = Assert.Single(await GetProgressAsync(userId));

        Assert.Equal((before.Id, 2, Clock.GetUtcNow()), (after.Id, after.Version, after.SyncedAt));
        Assert.Equal((volumes, chapters, expectedStatus), (after.ProgressVolumes, after.ProgressChapters, after.ListStatus));
    }

    /// <summary>
    /// Unchanged progress is not written, so it is not sent to the clients again
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task UnchangedProgressIsNotWritten()
    {
        await CreateSeriesAsync(1);

        var userId = await CreateLinkedUserAsync();

        Server.RespondList(FakeAniListServer.CreateListEntry(1));

        await SyncAsync(userId);

        var before = Assert.Single(await GetProgressAsync(userId));

        Clock.AdvanceSeconds(3600);

        Assert.Equal(ReadingProgressSyncStatus.Synchronized, await SyncAsync(userId));

        var after = Assert.Single(await GetProgressAsync(userId));

        Assert.Equal(2, Server.Requests.Count);
        Assert.Equal((before.Version, before.ChangeSequence, before.SyncedAt), (after.Version, after.ChangeSequence, after.SyncedAt));
    }

    /// <summary>
    /// Progress whose entry was removed from the list becomes a tombstone, and a returning entry is stored again
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task RemovedEntryIsDeleted()
    {
        await CreateSeriesAsync(1, 2);

        var userId = await CreateLinkedUserAsync();

        Server.RespondList(FakeAniListServer.CreateListEntry(1), FakeAniListServer.CreateListEntry(2));
        Server.RespondList(FakeAniListServer.CreateListEntry(2));
        Server.RespondList(FakeAniListServer.CreateListEntry(1), FakeAniListServer.CreateListEntry(2));

        await SyncAsync(userId);

        var before = await GetProgressAsync(userId);

        await SyncAsync(userId);

        Assert.Equal([2], (await GetProgressAsync(userId)).Select(progress => progress.AniListMediaId));
        Assert.True(await IsTombstoneAsync(before[0].Id));

        await SyncAsync(userId);

        var after = await GetProgressAsync(userId);

        Assert.Equal([1, 2], after.Select(progress => progress.AniListMediaId));
        Assert.NotEqual(before[0].Id, after[0].Id);
        Assert.Equal(before[1].Id, after[1].Id);
    }

    /// <summary>
    /// Progress of a deleted series becomes a tombstone
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task ProgressOfDeletedSeriesIsDeleted()
    {
        await CreateSeriesAsync(1);

        var userId = await CreateLinkedUserAsync();

        Server.RespondList(FakeAniListServer.CreateListEntry(1));

        await SyncAsync(userId);

        var before = Assert.Single(await GetProgressAsync(userId));

        await DeleteSeriesAsync(1);
        await SyncAsync(userId);

        Assert.Empty(await GetProgressAsync(userId));
        Assert.True(await IsTombstoneAsync(before.Id));
    }

    /// <summary>
    /// Every user has progress of their own, also if two users have linked the same account
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task UsersHaveOwnProgress()
    {
        await CreateSeriesAsync(1);

        var firstId = await CreateLinkedUserAsync();
        var secondId = await CreateLinkedUserAsync();

        Server.RespondList(FakeAniListServer.CreateListEntry(1));
        Server.RespondList(FakeAniListServer.CreateListEntry(1, 2));
        Server.RespondList();

        await SyncAsync(firstId);
        await SyncAsync(secondId);

        Assert.Equal(1, Assert.Single(await GetProgressAsync(firstId)).ProgressVolumes);
        Assert.Equal(2, Assert.Single(await GetProgressAsync(secondId)).ProgressVolumes);

        await SyncAsync(firstId);

        Assert.Empty(await GetProgressAsync(firstId));
        Assert.Single(await GetProgressAsync(secondId));
    }

    /// <summary>
    /// A rejected token marks the link as expired, which keeps the progress and ends the requests for this user
    /// </summary>
    /// <param name="statusCode">Status code AniList answers with</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(400)]
    [InlineData(401)]
    public async Task RejectedTokenExpiresLink(int statusCode)
    {
        await CreateSeriesAsync(1);

        var userId = await CreateLinkedUserAsync();

        Server.RespondList(FakeAniListServer.CreateListEntry(1));
        Server.Respond(statusCode, """{ "data": null, "errors": [{ "message": "Invalid token" }] }""");

        await SyncAsync(userId);

        Clock.AdvanceSeconds(3600);

        Assert.Equal(ReadingProgressSyncStatus.NotLinked, await SyncAsync(userId));
        Assert.Equal(ReadingProgressSyncStatus.NotLinked, await SyncAsync(userId));

        var user = await GetUserAsync(userId);

        Assert.Equal((7, "Account", Clock.GetUtcNow()), (user.AniListUserId, user.AniListUserName, user.AniListTokenExpiresAt));
        Assert.NotNull(user.AniListTokenEncrypted);
        Assert.Single(await GetProgressAsync(userId));
        Assert.Equal(2, Server.Requests.Count);
    }

    /// <summary>
    /// A token that cannot be decrypted marks the link as expired without a request, also for a manual synchronization, which then does not count for the limit
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task UndecryptableTokenExpiresLink()
    {
        var userId = await CreateLinkedUserAsync();

        await ChangeUserAsync(userId, user => user.AniListTokenEncrypted = "not encrypted");

        Assert.Equal(ReadingProgressSyncStatus.NotLinked, (await SyncManuallyAsync(userId)).Status);
        Assert.Equal(Clock.GetUtcNow(), (await GetUserAsync(userId)).AniListTokenExpiresAt);
        Assert.Empty(Server.Requests);

        await ChangeUserAsync(userId,
                              user =>
                              {
                                  user.AniListTokenEncrypted = Protect("token");
                                  user.AniListTokenExpiresAt = Clock.GetUtcNow().AddDays(1);
                              });

        Server.RespondList();

        Assert.Equal(ReadingProgressSyncStatus.Synchronized, (await SyncManuallyAsync(userId)).Status);
        Assert.Equal(ReadingProgressSyncStatus.Throttled, (await SyncManuallyAsync(userId)).Status);
    }

    /// <summary>
    /// A user without a link and an unknown user are not synchronized
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task MissingLinkIsReported()
    {
        var userId = await CreateLinkedUserAsync();

        await UnlinkAsync(userId);

        Assert.Equal(ReadingProgressSyncStatus.NotLinked, await SyncAsync(userId));
        Assert.Equal(ReadingProgressSyncStatus.UserNotFound, await SyncAsync(Guid.CreateVersion7()));
        Assert.Empty(Server.Requests);
    }

    /// <summary>
    /// If only a part of the list could be read, neither the progress nor the link changes
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task FailureKeepsProgress()
    {
        await CreateSeriesAsync(1, 2);

        var userId = await CreateLinkedUserAsync();

        Server.RespondList(FakeAniListServer.CreateListEntry(1), FakeAniListServer.CreateListEntry(2));
        Server.Respond(200, FakeAniListServer.CreateListResult(true, FakeAniListServer.CreateListEntry(1, 5)));
        Server.Respond(400, """{ "data": null, "errors": [{ "message": "Syntax Error" }] }""");

        await SyncAsync(userId);

        await Assert.ThrowsAsync<AniListException>(() => SyncAsync(userId));

        Assert.Equal([(1, 1), (2, 1)], (await GetProgressAsync(userId)).Select(progress => (progress.AniListMediaId, progress.ProgressVolumes)));
        Assert.Equal(Clock.GetUtcNow().AddDays(1), (await GetUserAsync(userId)).AniListTokenExpiresAt);
        Assert.Equal(3, Server.Requests.Count);
    }

    /// <summary>
    /// A list that arrives after its account was unlinked or replaced is not stored
    /// </summary>
    /// <param name="isReplaced">Whether another account was linked instead</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AccountUnlinkedDuringSyncStoresNothing(bool isReplaced)
    {
        await CreateSeriesAsync(1);

        var userId = await CreateLinkedUserAsync();
        var response = Server.HoldResponse(200, FakeAniListServer.CreateListResult(false, FakeAniListServer.CreateListEntry(1)));
        var sync = SyncAsync(userId);

        await Server.WaitForRequestAsync();

        if (isReplaced)
        {
            await ChangeUserAsync(userId, user => user.AniListUserId = 8);
        }
        else
        {
            await UnlinkAsync(userId);
        }

        response.SetResult();

        Assert.Equal(ReadingProgressSyncStatus.NotLinked, await sync);
        Assert.Empty(await GetProgressAsync(userId));
    }

    /// <summary>
    /// If the account was linked again while AniList rejected the previous token, the new link stays valid
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task NewLinkSurvivesRejectedOldToken()
    {
        var userId = await CreateLinkedUserAsync();
        var response = Server.HoldResponse(401, string.Empty);
        var sync = SyncAsync(userId);

        await Server.WaitForRequestAsync();
        await ChangeUserAsync(userId, user => user.AniListTokenEncrypted = Protect("new-token"));

        response.SetResult();

        await sync;

        Assert.Equal(Clock.GetUtcNow().AddDays(1), (await GetUserAsync(userId)).AniListTokenExpiresAt);
    }

    /// <summary>
    /// Two synchronizations run one after another, so an older list never overwrites a newer one
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task SimultaneousSyncsRunOneAfterAnother()
    {
        await CreateSeriesAsync(1);

        var userId = await CreateLinkedUserAsync();
        var response = Server.HoldResponse(200, FakeAniListServer.CreateListResult(false, FakeAniListServer.CreateListEntry(1)));

        Server.RespondList(FakeAniListServer.CreateListEntry(1, 2));

        var first = SyncAsync(userId);

        await Server.WaitForRequestAsync();

        var second = SyncAsync(userId);

        await Task.Delay(TimeSpan.FromMilliseconds(500), TestContext.Current.CancellationToken);

        Assert.Single(Server.Requests);
        Assert.False(second.IsCompleted);

        response.SetResult();

        Assert.Equal(ReadingProgressSyncStatus.Synchronized, await first);
        Assert.Equal(ReadingProgressSyncStatus.Synchronized, await second);
        Assert.Equal(2, Assert.Single(await GetProgressAsync(userId)).ProgressVolumes);
    }

    /// <summary>
    /// A manual synchronization ends after 90 seconds, which include waiting for another synchronization
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task ManualSyncIsLimitedInTime()
    {
        var firstId = await CreateLinkedUserAsync();
        var secondId = await CreateLinkedUserAsync(8);

        Server.HoldResponse();

        var running = SyncAsync(firstId);

        await Server.WaitForRequestAsync();

        // The time limit starts before the call returns.
        var waiting = SyncManuallyAsync(secondId);

        Clock.AdvanceSeconds(89);

        Assert.False(waiting.IsCompleted);

        Clock.AdvanceSeconds(1);

        var exception = await Assert.ThrowsAsync<AniListException>(() => waiting);

        Assert.Null(exception.RetryAfter);
        Assert.IsAssignableFrom<OperationCanceledException>(exception.InnerException);
        await Assert.ThrowsAsync<AniListException>(() => running);
        Assert.DoesNotContain(Server.Requests, request => request.Headers?["Authorization"].ToString() == "Bearer token-8");
    }

    /// <summary>
    /// Synchronizes a user like the background service
    /// </summary>
    /// <param name="userId">Identifier of the user</param>
    /// <returns>The outcome</returns>
    private async Task<ReadingProgressSyncStatus> SyncAsync(Guid userId)
    {
        await using (var scope = Services.CreateAsyncScope())
        {
            var result = await scope.ServiceProvider
                                    .GetRequiredService<ReadingProgressSyncService>()
                                    .SyncAsync(userId, TestContext.Current.CancellationToken)
                                    .WaitAsync(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken);

            return result.Status;
        }
    }

    /// <summary>
    /// Synchronizes a user like the endpoint
    /// </summary>
    /// <param name="userId">Identifier of the user</param>
    /// <returns>The result</returns>
    private async Task<ReadingProgressSyncResult> SyncManuallyAsync(Guid userId)
    {
        await using (var scope = Services.CreateAsyncScope())
        {
            return await scope.ServiceProvider
                              .GetRequiredService<ReadingProgressSyncService>()
                              .SyncManuallyAsync(userId, TestContext.Current.CancellationToken)
                              .WaitAsync(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken);
        }
    }

    /// <summary>
    /// Unlinks the account of a user
    /// </summary>
    /// <param name="userId">Identifier of the user</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task UnlinkAsync(Guid userId)
    {
        await using (var scope = Services.CreateAsyncScope())
        {
            Assert.True(await scope.ServiceProvider
                                   .GetRequiredService<AniListLinkService>()
                                   .UnlinkAsync(userId, TestContext.Current.CancellationToken));
        }
    }

    /// <summary>
    /// Checks whether progress is stored as deleted
    /// </summary>
    /// <param name="id">Identifier of the progress</param>
    /// <returns><see langword="true"/> if the progress is a tombstone</returns>
    private Task<bool> IsTombstoneAsync(Guid id)
    {
        return UseContextAsync(context => context.ReadingProgress
                                                 .IgnoreQueryFilters()
                                                 .AnyAsync(progress => progress.Id == id && progress.IsDeleted, TestContext.Current.CancellationToken));
    }

    #endregion // Methods
}