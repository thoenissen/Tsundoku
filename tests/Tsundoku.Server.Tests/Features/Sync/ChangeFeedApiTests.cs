using System.Net;
using System.Text.Json;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Tsundoku.Data.Entities;
using Tsundoku.Server.Infrastructure.Settings;
using Tsundoku.Server.Tests.Infrastructure;
using Tsundoku.Shared.Features.Progress;

namespace Tsundoku.Server.Tests.Features.Sync;

/// <summary>
/// Tests reading the change feed through the API
/// </summary>
[Trait("Category", "Integration")]
public sealed class ChangeFeedApiTests : SyncApiTestBase
{
    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="ChangeFeedApiTests"/> class
    /// </summary>
    /// <param name="database">Fixture providing the database</param>
    public ChangeFeedApiTests(PostgreSqlFixture database)
        : base(database)
    {
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// A cursor that is not a number is rejected
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task NonNumericCursorIsRejected()
    {
        using (var response = await Client.GetAsync($"{ChangesPath}?since=abc", TestContext.Current.CancellationToken))
        {
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }
    }

    /// <summary>
    /// Only entities changed after the cursor are returned, including deleted ones
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task OnlyChangesAfterCursorAreReturned()
    {
        var series = SyncCommandFactory.CreateSeries();
        var edition = SyncCommandFactory.CreateEdition(series.EntityId);
        var volume = SyncCommandFactory.CreateVolume(edition.EntityId);
        var otherVolume = SyncCommandFactory.CreateVolume(edition.EntityId, 2);

        await ApplyAsync(series, edition, volume, otherVolume);

        var first = await GetChangesAsync();

        Assert.Equal([series.EntityId], first.Series.Select(entity => entity.Id));
        Assert.Equal([edition.EntityId], first.Editions.Select(entity => entity.Id));
        Assert.Equal([volume.EntityId, otherVolume.EntityId], first.Volumes.Select(entity => entity.Id));

        await ApplyAsync(SyncCommandFactory.UpdateSeries(series.EntityId, 1), SyncCommandFactory.DeleteVolume(volume.EntityId));

        var second = await GetChangesAsync(first.Cursor);

        Assert.True(second.Cursor > first.Cursor);
        Assert.Equal("Changed series", Assert.Single(second.Series).TitleRomaji);
        Assert.Empty(second.Editions);

        var deletedVolume = Assert.Single(second.Volumes);

        Assert.Equal(volume.EntityId, deletedVolume.Id);
        Assert.True(deletedVolume.IsDeleted);
    }

    /// <summary>
    /// The whole collection is returned without a cursor and for a cursor of another database, and only changes for the cursor and the database
    /// of the last response
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task CursorOfOtherDatabaseReturnsCollection()
    {
        var series = SyncCommandFactory.CreateSeries();

        await ApplyAsync(series);

        var complete = await GetChangesAsync();
        var unchanged = await GetChangesAsync(complete.Cursor, complete.DatabaseId);
        var withoutDatabase = await GetChangesAsync(complete.Cursor);
        var restored = await GetChangesAsync(complete.Cursor, "other database");

        Assert.True(complete.IsComplete);

        Assert.False(unchanged.IsComplete);
        Assert.Empty(unchanged.Series);

        Assert.False(withoutDatabase.IsComplete);
        Assert.Empty(withoutDatabase.Series);

        Assert.True(restored.IsComplete);
        Assert.Equal(series.EntityId, Assert.Single(restored.Series).Id);
        Assert.Equal((complete.Cursor, complete.DatabaseId), (restored.Cursor, restored.DatabaseId));
    }

    /// <summary>
    /// Without changes the cursor stays the same
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task CursorIsKeptWithoutChanges()
    {
        await ApplyAsync(SyncCommandFactory.CreateSeries());

        var first = await GetChangesAsync();
        var second = await GetChangesAsync(first.Cursor);

        Assert.True(first.Cursor > 0);
        Assert.Equal(first.Cursor, second.Cursor);
        Assert.Empty(second.Series);
        Assert.Empty(second.Editions);
        Assert.Empty(second.Volumes);
        Assert.Empty(second.Orders);
        Assert.Empty(second.OrderItems);
        Assert.Empty(second.ReadingProgress);
        Assert.Empty(second.VolumeReadOverrides);
        Assert.Empty(second.UnresolvedScans);
        Assert.Empty(second.Users);
    }

    /// <summary>
    /// A new and a changed user move the cursor and are not returned again
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task UsersMoveCursor()
    {
        var first = await GetChangesAsync();
        var alice = Assert.Single(first.Users);

        Assert.True(first.Cursor > 0);
        Assert.Equal(("Alice", null), (alice.DisplayName, alice.AvatarImageId));

        using (await CreateSignedInClientAsync("Bob"))
        {
            var second = await GetChangesAsync(first.Cursor);

            Assert.True(second.Cursor > first.Cursor);
            Assert.Equal("Bob", Assert.Single(second.Users).DisplayName);

            var avatarImageId = await UseContextAsync(async context =>
                                                      {
                                                          var avatar = new CoverImage
                                                                       {
                                                                           Id = Guid.CreateVersion7(),
                                                                           ContentType = "image/png",
                                                                           Data = [1, 2, 3]
                                                                       };
                                                          var user = await context.AppUsers.SingleAsync(user => user.Id == alice.Id, TestContext.Current.CancellationToken);

                                                          context.CoverImages.Add(avatar);
                                                          user.AniListAvatarImageId = avatar.Id;

                                                          await context.SaveChangesAsync(TestContext.Current.CancellationToken);

                                                          return avatar.Id;
                                                      });

            var third = await GetChangesAsync(second.Cursor);

            Assert.Equal((alice.Id, avatarImageId), (Assert.Single(third.Users).Id, third.Users[0].AvatarImageId));
            Assert.Empty((await GetChangesAsync(third.Cursor)).Users);
        }
    }

    /// <summary>
    /// A change of an order or an order item moves the cursor and is not returned again
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task OrderChangesMoveCursor()
    {
        var series = SyncCommandFactory.CreateSeries();
        var edition = SyncCommandFactory.CreateEdition(series.EntityId);
        var volume = SyncCommandFactory.CreateVolume(edition.EntityId);
        var item = SyncCommandFactory.OrderItem(volume.EntityId);
        var order = SyncCommandFactory.CreateOrder(item);

        await ApplyAsync(series, edition, volume, order);

        var created = await GetChangesAsync();

        Assert.Equal([order.EntityId], created.Orders.Select(entity => entity.Id));
        Assert.Equal([item.Id], created.OrderItems.Select(entity => entity.Id));

        await ApplyAsync(SyncCommandFactory.UpdateOrder(order.EntityId, 1));

        var orderChange = await GetChangesAsync(created.Cursor);

        Assert.True(orderChange.Cursor > created.Cursor);
        Assert.Equal((order.EntityId, 2), (Assert.Single(orderChange.Orders).Id, orderChange.Orders[0].Version));
        Assert.Empty(orderChange.OrderItems);
        Assert.Empty(orderChange.Volumes);

        await ApplyAsync(SyncCommandFactory.UpdateOrderItem(item.Id, 1, 9.99m));

        var itemChange = await GetChangesAsync(orderChange.Cursor);

        Assert.True(itemChange.Cursor > orderChange.Cursor);
        Assert.Equal((item.Id, 2), (Assert.Single(itemChange.OrderItems).Id, itemChange.OrderItems[0].Version));
        Assert.Empty(itemChange.Orders);

        var unchanged = await GetChangesAsync(itemChange.Cursor);

        Assert.Equal(itemChange.Cursor, unchanged.Cursor);
        Assert.Empty(unchanged.OrderItems);
    }

    /// <summary>
    /// The reading progress of every user is returned with all values, moves the cursor, and is returned as a tombstone after its deletion
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task ReadingProgressMovesCursor()
    {
        using (await CreateSignedInClientAsync("Bob"))
        {
            var progress = await UseContextAsync(async context =>
                                                 {
                                                     var progress = await context.AppUsers
                                                                                 .Select(user => new ReadingProgress
                                                                                                 {
                                                                                                     UserId = user.Id,
                                                                                                     AniListMediaId = 1,
                                                                                                     ProgressVolumes = 2,
                                                                                                     ProgressChapters = 14,
                                                                                                     ListStatus = ReadingListStatus.Paused
                                                                                                 })
                                                                                 .ToListAsync(TestContext.Current.CancellationToken);

                                                     context.ReadingProgress.AddRange(progress);

                                                     await context.SaveChangesAsync(TestContext.Current.CancellationToken);

                                                     return progress;
                                                 });

            Assert.Equal(2, progress.Count);

            var created = await GetChangesAsync();

            Assert.Equal(progress.Max(entity => entity.ChangeSequence), created.Cursor);
            Assert.Equal(progress.Select(entity => (entity.Id, 1L, false, entity.UserId, 1, 2, 14, (ReadingListStatus?)ReadingListStatus.Paused)).Order(),
                         created.ReadingProgress.Select(entity => (entity.Id, entity.Version, entity.IsDeleted, entity.UserId, entity.AniListMediaId, entity.ProgressVolumes, entity.ProgressChapters, entity.ListStatus)).Order());

            await UseContextAsync(async context =>
                                  {
                                      context.ReadingProgress.Remove(await context.ReadingProgress.SingleAsync(entity => entity.Id == progress[0].Id, TestContext.Current.CancellationToken));

                                      return await context.SaveChangesAsync(TestContext.Current.CancellationToken);
                                  });

            var deleted = await GetChangesAsync(created.Cursor);

            Assert.True(deleted.Cursor > created.Cursor);
            Assert.Equal((progress[0].Id, true), (Assert.Single(deleted.ReadingProgress).Id, deleted.ReadingProgress[0].IsDeleted));
        }
    }

    /// <summary>
    /// Every response contains the configured time zone, so a changed one arrives although the cursor stays the same
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task TimeZoneIsReturned()
    {
        var first = await GetChangesAsync();

        Assert.Equal(GeneralOptions.DefaultTimeZone, first.TimeZone);

        await Factory.Services
                     .GetRequiredService<SystemSettingsService>()
                     .SetAsync(SystemSettingKeys.GeneralTimeZone, "Asia/Tokyo", false, TestContext.Current.CancellationToken);

        var second = await GetChangesAsync(first.Cursor);

        Assert.Equal((first.Cursor, "Asia/Tokyo"), (second.Cursor, second.TimeZone));
    }

    /// <summary>
    /// The feed contains no cover images, no setting except the time zone, and nothing about a user except the name and the avatar
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task CoverImagesAndOtherValuesOfUsersAreNotReturned()
    {
        await UseContextAsync(context =>
                              {
                                  context.CoverImages.Add(new CoverImage
                                                          {
                                                              Id = Guid.CreateVersion7(),
                                                              ContentType = "image/png",
                                                              Data = [1, 2, 3]
                                                          });

                                  return context.SaveChangesAsync(TestContext.Current.CancellationToken);
                              });

        using (var document = JsonDocument.Parse(await Client.GetStringAsync(ChangesPath, TestContext.Current.CancellationToken)))
        {
            var root = document.RootElement;

            Assert.Equal(["cursor", "databaseId", "editions", "isComplete", "orderItems", "orders", "readingProgress", "series", "timeZone", "unresolvedScans", "users", "volumeReadOverrides", "volumes"], root.EnumerateObject().Select(property => property.Name).Order(StringComparer.Ordinal));
            Assert.Equal(["avatarImageId", "displayName", "id", "isDeleted", "version"],
                         Assert.Single(root.GetProperty("users").EnumerateArray()).EnumerateObject().Select(property => property.Name).Order(StringComparer.Ordinal));
        }
    }

    #endregion // Methods
}