using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json.Serialization;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

using Tsundoku.Data;
using Tsundoku.Data.Entities;
using Tsundoku.Server.Features.Sync;
using Tsundoku.Server.Tests.Features.Covers;
using Tsundoku.Server.Tests.Infrastructure;
using Tsundoku.Server.Tests.Infrastructure.Logging;
using Tsundoku.Shared.Features.Series;
using Tsundoku.Shared.Features.Sync;
using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Server.Tests.Features.Sync;

/// <summary>
/// Tests executing commands through the API
/// </summary>
[Trait("Category", "Integration")]
public sealed class SyncCommandApiTests : SyncApiTestBase
{
    #region Constants

    /// <summary>
    /// Valid ISBN
    /// </summary>
    private const string Isbn = "9783551790019";

    #endregion // Constants

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="SyncCommandApiTests"/> class
    /// </summary>
    /// <param name="database">Fixture providing the database</param>
    public SyncCommandApiTests(PostgreSqlFixture database)
        : base(database)
    {
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// A command sent twice is applied once
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task RepeatedCommandIsAppliedOnce()
    {
        var create = SyncCommandFactory.CreateSeries();
        var update = SyncCommandFactory.UpdateSeries(create.EntityId, 1);

        await ApplyAsync(create, update);

        var results = await SendAsync(update);

        Assert.Equal(SyncCommandStatus.Duplicate, results[0].Status);
        Assert.Equal(2, (await GetSeriesAsync(create.EntityId)).Version);
        Assert.Equal(1, await CountLogEntriesAsync(update));
    }

    /// <summary>
    /// A command sent twice at the same time is applied once
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task SimultaneousRepeatedCommandIsAppliedOnce()
    {
        var create = SyncCommandFactory.CreateSeries();
        var update = SyncCommandFactory.UpdateSeries(create.EntityId, 1);

        await ApplyAsync(create);

        var results = await Task.WhenAll(SendAsync(update), SendAsync(update));

        Assert.Equal([SyncCommandStatus.Applied, SyncCommandStatus.Duplicate], results.Select(result => result[0].Status).Order());
        Assert.Equal(2, (await GetSeriesAsync(create.EntityId)).Version);
        Assert.Equal(1, await CountLogEntriesAsync(update));
    }

    /// <summary>
    /// A command based on an outdated version overwrites the newer change and is logged as a conflict
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task OutdatedBaseVersionWinsAndIsLogged()
    {
        var create = SyncCommandFactory.CreateSeries();
        var outdated = SyncCommandFactory.UpdateSeries(create.EntityId, 1, "Outdated");

        await ApplyAsync(create, SyncCommandFactory.UpdateSeries(create.EntityId, 1, "Newer"));

        Assert.Empty(GetWarnings());

        var results = await SendAsync(outdated);
        var series = await GetSeriesAsync(create.EntityId);

        Assert.Equal((SyncCommandStatus.Conflict, null), (results[0].Status, results[0].Error));
        Assert.Equal("Outdated", series.TitleRomaji);
        Assert.Equal(3, series.Version);
        Assert.Equal(1, await CountLogEntriesAsync(outdated));

        AssertWarning(Assert.Single(GetWarnings()), outdated, 2, series.UpdatedBy);
    }

    /// <summary>
    /// A rejected command neither changes anything nor stops the other commands of the request
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task RejectedCommandDoesNotAffectOthers()
    {
        var edition = await CreateEditionAsync();
        var first = SyncCommandFactory.CreateVolume(edition, 1, Isbn);
        var duplicate = SyncCommandFactory.CreateVolume(edition, 2, Isbn);
        var last = SyncCommandFactory.CreateVolume(edition, 3);

        var results = await SendAsync(first, duplicate, last);

        Assert.Equal([SyncCommandStatus.Applied, SyncCommandStatus.Rejected, SyncCommandStatus.Applied], results.Select(result => result.Status));
        Assert.Equal([null, SyncCommandError.DuplicateIsbn, null], results.Select(result => result.Error));

        var changes = await GetChangesAsync();

        Assert.Equal([first.EntityId, last.EntityId], changes.Volumes.OrderBy(volume => volume.Number).Select(volume => volume.Id));
        Assert.Equal(1, await CountLogEntriesAsync(first));
        Assert.Equal(0, await CountLogEntriesAsync(duplicate));
        Assert.Equal(1, await CountLogEntriesAsync(last));
    }

    /// <summary>
    /// A deletion stands: later changes of the entity are rejected and logged
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task ChangeOfDeletedEntityIsRejectedAndLogged()
    {
        var series = SyncCommandFactory.CreateSeries();
        var edition = SyncCommandFactory.CreateEdition(series.EntityId);
        var volume = SyncCommandFactory.CreateVolume(edition.EntityId);

        await ApplyAsync(series, edition, volume, SyncCommandFactory.DeleteSeries(series.EntityId));

        var before = await GetChangesAsync();

        SyncCommand[] changes = [
                                    SyncCommandFactory.UpdateSeries(series.EntityId, 1),
                                    SyncCommandFactory.SetSeriesCover(series.EntityId, 1, null),
                                    SyncCommandFactory.UpdateEdition(edition.EntityId, 1),
                                    SyncCommandFactory.UpdateVolume(volume.EntityId, 1),
                                    SyncCommandFactory.SetStatus(volume.EntityId, 1, VolumeStatus.Received),
                                    SyncCommandFactory.SetCover(volume.EntityId, 1, null),
                                    SyncCommandFactory.MarkVolumeReceived(volume.EntityId, 1)
                                ];

        var results = await SendAsync(changes);

        Assert.All(results, AssertDeleted);

        var after = await GetChangesAsync();

        Assert.Equal(before.Series, after.Series);
        Assert.Equal(before.Editions, after.Editions);
        Assert.Equal(before.Volumes, after.Volumes);
        Assert.Equal(before.Cursor, after.Cursor);
        Assert.True(Assert.Single(after.Volumes).IsDeleted);

        var warnings = GetWarnings();
        var userId = (await GetSeriesAsync(series.EntityId)).UpdatedBy;

        Assert.Equal(changes.Length, warnings.Count);

        foreach (var (warning, change) in warnings.Zip(changes))
        {
            AssertWarning(warning, change, 2, userId);

            Assert.Equal(0, await CountLogEntriesAsync(change));
        }
    }

    /// <summary>
    /// Creating an entity below a deleted parent is rejected and logged, because the user loses the input
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task CreateBelowDeletedParentIsRejectedAndLogged()
    {
        var series = SyncCommandFactory.CreateSeries();
        var edition = SyncCommandFactory.CreateEdition(series.EntityId);

        await ApplyAsync(series, edition, SyncCommandFactory.DeleteSeries(series.EntityId));

        SyncCommand[] creations = [
                                      SyncCommandFactory.CreateEdition(series.EntityId),
                                      SyncCommandFactory.CreateVolume(edition.EntityId)
                                  ];

        var results = await SendAsync(creations);

        Assert.All(results, AssertDeleted);

        var warnings = GetWarnings();
        var userId = (await GetSeriesAsync(series.EntityId)).UpdatedBy;

        Assert.Equal(creations.Length, warnings.Count);
        AssertWarning(warnings[0], creations[0], 2, userId);
        AssertWarning(warnings[1], creations[1], 2, userId);

        var changes = await GetChangesAsync();

        Assert.Single(changes.Editions);
        Assert.Empty(changes.Volumes);
    }

    /// <summary>
    /// Creating an entity below an unknown parent is rejected
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task CreateBelowUnknownParentIsRejected()
    {
        var results = await SendAsync(SyncCommandFactory.CreateEdition(Guid.CreateVersion7()),
                                      SyncCommandFactory.CreateVolume(Guid.CreateVersion7()));

        Assert.All(results, result => AssertRejected(SyncCommandError.NotFound, result));
        Assert.Empty(GetWarnings());
    }

    /// <summary>
    /// Changing and deleting unknown entities is rejected
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task ChangeOfUnknownEntityIsRejected()
    {
        var id = Guid.CreateVersion7();

        var results = await SendAsync(SyncCommandFactory.UpdateSeries(id, 1),
                                      SyncCommandFactory.SetSeriesCover(id, 1, null),
                                      SyncCommandFactory.DeleteSeries(id),
                                      SyncCommandFactory.UpdateEdition(id, 1),
                                      SyncCommandFactory.DeleteEdition(id),
                                      SyncCommandFactory.UpdateVolume(id, 1),
                                      SyncCommandFactory.DeleteVolume(id),
                                      SyncCommandFactory.SetStatus(id, 1, VolumeStatus.Ordered),
                                      SyncCommandFactory.SetCover(id, 1, null),
                                      SyncCommandFactory.MarkVolumeReceived(id, 1),
                                      SyncCommandFactory.UpdateOrder(id, 1),
                                      SyncCommandFactory.UpdateOrderItem(id, 1),
                                      SyncCommandFactory.CancelOrderItem(id, 1),
                                      SyncCommandFactory.DeleteOrder(id));

        Assert.All(results, result => AssertRejected(SyncCommandError.NotFound, result));
    }

    /// <summary>
    /// Deleting an entity that is already deleted succeeds without changing it
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task DeletingDeletedEntityChangesNothing()
    {
        var series = SyncCommandFactory.CreateSeries();
        var edition = SyncCommandFactory.CreateEdition(series.EntityId);
        var volume = SyncCommandFactory.CreateVolume(edition.EntityId);
        var order = SyncCommandFactory.CreateOrder(SyncCommandFactory.OrderItem(volume.EntityId));

        await ApplyAsync(series, edition, volume, order, SyncCommandFactory.DeleteOrder(order.EntityId), SyncCommandFactory.DeleteSeries(series.EntityId));

        var before = await GetChangesAsync();

        await ApplyAsync(SyncCommandFactory.DeleteSeries(series.EntityId),
                         SyncCommandFactory.DeleteEdition(edition.EntityId),
                         SyncCommandFactory.DeleteVolume(volume.EntityId),
                         SyncCommandFactory.DeleteOrder(order.EntityId));

        var after = await GetChangesAsync();

        Assert.Equal(before.Cursor, after.Cursor);
        Assert.Equal(2, Assert.Single(after.Series).Version);
        Assert.Equal(2, Assert.Single(after.Editions).Version);
        Assert.Equal(4, Assert.Single(after.Volumes).Version);
        Assert.Equal(2, Assert.Single(after.Orders).Version);
        Assert.Equal(2, Assert.Single(after.OrderItems).Version);
        Assert.Empty(GetWarnings());
    }

    /// <summary>
    /// Creating an entity with the identifier of an existing or deleted one is rejected
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task CreateWithExistingIdIsRejected()
    {
        var series = SyncCommandFactory.CreateSeries();
        var edition = SyncCommandFactory.CreateEdition(series.EntityId);
        var volume = SyncCommandFactory.CreateVolume(edition.EntityId);
        var otherSeries = SyncCommandFactory.CreateSeries(2);

        await ApplyAsync(series, edition, volume, otherSeries, SyncCommandFactory.DeleteSeries(otherSeries.EntityId));

        var results = await SendAsync(series with
                                             {
                                                 CommandId = Guid.CreateVersion7(),
                                                 AniListMediaId = 3
                                             },
                                      edition with
                                              {
                                                  CommandId = Guid.CreateVersion7()
                                              },
                                      volume with
                                             {
                                                 CommandId = Guid.CreateVersion7()
                                             },
                                      otherSeries with
                                                  {
                                                      CommandId = Guid.CreateVersion7()
                                                  });

        Assert.All(results, result => AssertRejected(SyncCommandError.AlreadyExists, result));
    }

    /// <summary>
    /// A medium on AniList can only be linked to one series, but a deleted series does not count
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task DuplicateAniListMediaIdIsRejected()
    {
        var series = SyncCommandFactory.CreateSeries();
        var duplicate = SyncCommandFactory.CreateSeries();

        await ApplyAsync(series);

        AssertRejected(SyncCommandError.DuplicateAniListMediaId, Assert.Single(await SendAsync(duplicate)));

        await ApplyAsync(SyncCommandFactory.DeleteSeries(series.EntityId), duplicate);
    }

    /// <summary>
    /// A volume cannot take over the ISBN of another volume, but keep its own
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task DuplicateIsbnOfUpdateIsRejected()
    {
        var edition = await CreateEditionAsync();
        var first = SyncCommandFactory.CreateVolume(edition, 1, Isbn);
        var second = SyncCommandFactory.CreateVolume(edition, 2);

        await ApplyAsync(first, second, SyncCommandFactory.UpdateVolume(first.EntityId, 1, 10, Isbn));

        AssertRejected(SyncCommandError.DuplicateIsbn, Assert.Single(await SendAsync(SyncCommandFactory.UpdateVolume(second.EntityId, 1, 2, Isbn))));
    }

    /// <summary>
    /// A series referring to an unknown or a deleted cover is rejected instead of ending as a server error, and the other commands are applied
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task UnknownCoverIsRejected()
    {
        var deletedCoverId = await UploadCoverAsync();

        await UseContextAsync(async context =>
                              {
                                  context.CoverImages.Remove(await context.CoverImages.SingleAsync(TestContext.Current.CancellationToken));

                                  return await context.SaveChangesAsync(TestContext.Current.CancellationToken);
                              });

        var independent = SyncCommandFactory.CreateSeries(3);
        var results = await SendAsync(SyncCommandFactory.CreateSeries() with
                                                                        {
                                                                            CoverImageId = Guid.CreateVersion7()
                                                                        },
                                      SyncCommandFactory.CreateSeries(2) with
                                                                         {
                                                                             CoverImageId = deletedCoverId
                                                                         },
                                      independent);

        AssertRejected(SyncCommandError.CoverNotFound, results[0]);
        AssertRejected(SyncCommandError.CoverNotFound, results[1]);

        Assert.Equal(SyncCommandStatus.Applied, results[2].Status);
        Assert.Equal(independent.EntityId, Assert.Single((await GetChangesAsync()).Series).Id);
    }

    /// <summary>
    /// A volume keeps its cover if the new one is unknown or deleted. The request does not end as a server error, and the other commands
    /// are applied
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task UnknownCoverOfVolumeIsRejected()
    {
        var volume = SyncCommandFactory.CreateVolume(await CreateEditionAsync());
        var coverId = await UploadCoverAsync();
        var deletedCoverId = await UploadCoverAsync();

        await ApplyAsync(volume, SyncCommandFactory.SetCover(volume.EntityId, 1, coverId));

        await UseContextAsync(async context =>
                              {
                                  context.CoverImages.Remove(await context.CoverImages.SingleAsync(image => image.Id == deletedCoverId, TestContext.Current.CancellationToken));

                                  return await context.SaveChangesAsync(TestContext.Current.CancellationToken);
                              });

        var results = await SendAsync(SyncCommandFactory.SetCover(volume.EntityId, 2, Guid.CreateVersion7()),
                                      SyncCommandFactory.SetCover(volume.EntityId, 2, deletedCoverId),
                                      SyncCommandFactory.SetStatus(volume.EntityId, 2, VolumeStatus.Ordered));

        AssertRejected(SyncCommandError.CoverNotFound, results[0]);
        AssertRejected(SyncCommandError.CoverNotFound, results[1]);

        Assert.Equal(SyncCommandStatus.Applied, results[2].Status);

        var stored = await GetVolumeAsync(volume.EntityId);

        Assert.Equal((3, coverId, VolumeStatus.Ordered), (stored.Version, stored.CoverImageId, stored.Status));
    }

    /// <summary>
    /// The cover of a volume is assigned, replaced and removed, and the change feed returns every step
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task VolumeCoverIsAssignedReplacedAndRemoved()
    {
        var volume = SyncCommandFactory.CreateVolume(await CreateEditionAsync(), 2, Isbn);

        await ApplyAsync(volume);

        var created = await GetVolumeAsync(volume.EntityId);
        var version = created.Version;

        foreach (var coverId in new Guid?[] { await UploadCoverAsync(), await UploadCoverAsync(), null })
        {
            await ApplyAsync(SyncCommandFactory.SetCover(volume.EntityId, version, coverId));

            version++;

            Assert.Equal(created with
                                 {
                                     Version = version,
                                     CoverImageId = coverId
                                 },
                         await GetVolumeAsync(volume.EntityId));
        }
    }

    /// <summary>
    /// An existing series keeps its cover if the new one is unknown or deleted. The request does not end as a server error, and the other
    /// commands are applied
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task UnknownCoverOfExistingSeriesIsRejected()
    {
        var series = SyncCommandFactory.CreateSeries();
        var independent = SyncCommandFactory.CreateSeries(2);
        var coverId = await UploadCoverAsync();
        var deletedCoverId = await UploadCoverAsync();

        await ApplyAsync(series, SyncCommandFactory.SetSeriesCover(series.EntityId, 1, coverId));

        await UseContextAsync(async context =>
                              {
                                  context.CoverImages.Remove(await context.CoverImages.SingleAsync(image => image.Id == deletedCoverId, TestContext.Current.CancellationToken));

                                  return await context.SaveChangesAsync(TestContext.Current.CancellationToken);
                              });

        var results = await SendAsync(SyncCommandFactory.SetSeriesCover(series.EntityId, 2, Guid.CreateVersion7()),
                                      SyncCommandFactory.SetSeriesCover(series.EntityId, 2, deletedCoverId),
                                      independent);

        AssertRejected(SyncCommandError.CoverNotFound, results[0]);
        AssertRejected(SyncCommandError.CoverNotFound, results[1]);

        Assert.Equal(SyncCommandStatus.Applied, results[2].Status);

        var changes = await GetChangesAsync();
        var stored = changes.Series.Single(entity => entity.Id == series.EntityId);

        Assert.Equal((2, coverId), (stored.Version, stored.CoverImageId));
        Assert.Contains(changes.Series, entity => entity.Id == independent.EntityId);
    }

    /// <summary>
    /// The cover of a series is assigned, replaced and removed without changing its other values, and the change feed returns every step
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task SeriesCoverIsAssignedReplacedAndRemoved()
    {
        await ApplyAsync(SyncCommandFactory.CreateSeries() with
                                                           {
                                                               TitleEnglish = "English",
                                                               AniListVolumeCount = 12,
                                                               PublicationStatus = PublicationStatus.Hiatus
                                                           });

        var created = Assert.Single((await GetChangesAsync()).Series);
        var version = created.Version;

        foreach (var coverId in new Guid?[] { await UploadCoverAsync(), await UploadCoverAsync(), null })
        {
            await ApplyAsync(SyncCommandFactory.SetSeriesCover(created.Id, version, coverId));

            version++;

            Assert.Equal(created with
                                 {
                                     Version = version,
                                     CoverImageId = coverId
                                 },
                         Assert.Single((await GetChangesAsync()).Series));
        }
    }

    /// <summary>
    /// Invalid values are rejected instead of ending as a server error
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task InvalidCommandIsRejected()
    {
        var edition = await CreateEditionAsync();
        var results = await SendAsync(SyncCommandFactory.CreateSeries() with
                                                                        {
                                                                            TitleRomaji = new string('a', SeriesLimits.TitleLength + 1)
                                                                        },
                                      SyncCommandFactory.CreateSeries() with
                                                                        {
                                                                            TitleRomaji = "a\0b"
                                                                        },
                                      SyncCommandFactory.CreateVolume(edition, isbn: "9783551790018"));

        Assert.All(results, result => AssertRejected(SyncCommandError.Invalid, result));

        var changes = await GetChangesAsync();

        Assert.Equal(edition, Assert.Single(changes.Editions).Id);
        Assert.Single(changes.Series);
        Assert.Empty(changes.Volumes);
    }

    /// <summary>
    /// Every command type registered in the contract is applied by the server
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task EveryCommandTypeIsHandled()
    {
        var series = SyncCommandFactory.CreateSeries();
        var edition = SyncCommandFactory.CreateEdition(series.EntityId);
        var volume = SyncCommandFactory.CreateVolume(edition.EntityId);
        var firstItem = SyncCommandFactory.OrderItem(volume.EntityId);
        var order = SyncCommandFactory.CreateOrder(firstItem);
        var secondItem = SyncCommandFactory.AddOrderItem(order.EntityId, volume.EntityId);

        var coverId = await UploadCoverAsync();
        var scan = SyncCommandFactory.CreateUnresolvedScan(Isbn);

        SyncCommand[] commands = [
                                     series,
                                     SyncCommandFactory.UpdateSeries(series.EntityId, 1),
                                     SyncCommandFactory.SetSeriesCover(series.EntityId, 2, coverId),
                                     edition,
                                     SyncCommandFactory.UpdateEdition(edition.EntityId, 1),
                                     volume,
                                     SyncCommandFactory.UpdateVolume(volume.EntityId, 1, isbn: Isbn),
                                     SyncCommandFactory.SetStatus(volume.EntityId, 2, VolumeStatus.Wishlist),
                                     SyncCommandFactory.SetCover(volume.EntityId, 3, coverId),
                                     SyncCommandFactory.SetReadOverride(await GetUserIdAsync(), volume.EntityId, true),
                                     scan,
                                     SyncCommandFactory.ResolveUnresolvedScan(scan.EntityId, volume.EntityId),
                                     SyncCommandFactory.DismissUnresolvedScan(scan.EntityId, 2),
                                     order,
                                     SyncCommandFactory.UpdateOrder(order.EntityId, 1),
                                     secondItem,
                                     SyncCommandFactory.UpdateOrderItem(firstItem.Id, 1, 9.99m),
                                     SyncCommandFactory.CancelOrderItem(secondItem.EntityId, 1),
                                     SyncCommandFactory.MarkVolumeReceived(volume.EntityId, 5),
                                     SyncCommandFactory.DeleteOrder(order.EntityId, 2),
                                     SyncCommandFactory.DeleteVolume(volume.EntityId, 6),
                                     SyncCommandFactory.DeleteEdition(edition.EntityId, 2),
                                     SyncCommandFactory.DeleteSeries(series.EntityId, 3)
                                 ];

        var registeredTypes = typeof(SyncCommand).GetCustomAttributes(typeof(JsonDerivedTypeAttribute), false)
                                                 .Cast<JsonDerivedTypeAttribute>()
                                                 .Select(attribute => attribute.DerivedType.Name);

        Assert.Equal(registeredTypes.Order(StringComparer.Ordinal), commands.Select(command => command.GetType().Name).Order(StringComparer.Ordinal));

        await ApplyAsync(commands);
    }

    /// <summary>
    /// Creating and updating entities stores every value and records the signed-in user
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task CreateAndUpdateStoreEveryValue()
    {
        var coverId = await UploadCoverAsync();

        var createSeries = SyncCommandFactory.CreateSeries(30002) with
                                                                  {
                                                                      Type = SeriesType.LightNovel,
                                                                      TitleEnglish = "English",
                                                                      TitleNative = "\u7A4D\u3093\u8AAD",
                                                                      CoverImageId = coverId,
                                                                      AniListVolumeCount = 12,
                                                                      PublicationStatus = PublicationStatus.Hiatus
                                                                  };

        var createEdition = SyncCommandFactory.CreateEdition(createSeries.EntityId) with
                                                                                    {
                                                                                        Language = EditionLanguage.En,
                                                                                        Publisher = "Publisher",
                                                                                        IsSpecialEdition = true
                                                                                    };

        var createVolume = SyncCommandFactory.CreateVolume(createEdition.EntityId, 2.5m, Isbn) with
                                                                                               {
                                                                                                   Label = "Label",
                                                                                                   ReleaseDate = new DateOnly(2026, 12, 15),
                                                                                                   ListPrice = 12.99m
                                                                                               };

        await ApplyAsync(createSeries, createEdition, createVolume);

        var created = await GetChangesAsync();

        var series = new SeriesDto
                     {
                         Id = createSeries.EntityId,
                         Version = 1,
                         AniListMediaId = 30002,
                         Type = SeriesType.LightNovel,
                         TitleRomaji = "Series",
                         TitleEnglish = "English",
                         TitleNative = "\u7A4D\u3093\u8AAD",
                         CoverImageId = coverId,
                         AniListVolumeCount = 12,
                         PublicationStatus = PublicationStatus.Hiatus
                     };

        var edition = new EditionDto
                      {
                          Id = createEdition.EntityId,
                          Version = 1,
                          SeriesId = createSeries.EntityId,
                          Name = "Edition",
                          Language = EditionLanguage.En,
                          Publisher = "Publisher",
                          IsSpecialEdition = true
                      };

        var volume = new VolumeDto
                     {
                         Id = createVolume.EntityId,
                         Version = 1,
                         EditionId = createEdition.EntityId,
                         Number = 2.5m,
                         Label = "Label",
                         Isbn = Isbn,
                         ReleaseDate = new DateOnly(2026, 12, 15),
                         ListPrice = 12.99m,
                         Status = VolumeStatus.NotOwned
                     };

        Assert.Equal([series], created.Series);
        Assert.Equal([edition], created.Editions);
        Assert.Equal([volume], created.Volumes);

        await ApplyAsync(SyncCommandFactory.SetStatus(volume.Id, 1, VolumeStatus.Wishlist),
                         SyncCommandFactory.UpdateSeries(series.Id, 1) with
                                                                       {
                                                                           TitleEnglish = "Changed English",
                                                                           TitleNative = "Changed native",
                                                                           AniListVolumeCount = 13,
                                                                           PublicationStatus = PublicationStatus.Finished
                                                                       },
                         SyncCommandFactory.UpdateEdition(edition.Id, 1) with
                                                                         {
                                                                             Publisher = "Changed publisher"
                                                                         },
                         SyncCommandFactory.UpdateVolume(volume.Id, 2, 3, "9783551790026") with
                                                                                           {
                                                                                               Label = "Changed label",
                                                                                               ReleaseDate = new DateOnly(2027, 1, 1),
                                                                                               ListPrice = 7.5m
                                                                                           });

        var updated = await GetChangesAsync();

        Assert.Equal([
                         series with
                                {
                                    Version = 2,
                                    Type = SeriesType.Manga,
                                    TitleRomaji = "Changed series",
                                    TitleEnglish = "Changed English",
                                    TitleNative = "Changed native",
                                    AniListVolumeCount = 13,
                                    PublicationStatus = PublicationStatus.Finished
                                }
                     ],
                     updated.Series);
        Assert.Equal([
                         edition with
                                 {
                                     Version = 2,
                                     Name = "Changed edition",
                                     Language = EditionLanguage.De,
                                     Publisher = "Changed publisher",
                                     IsSpecialEdition = false
                                 }
                     ],
                     updated.Editions);
        Assert.Equal([
                         volume with
                                {
                                    Version = 3,
                                    Number = 3,
                                    Label = "Changed label",
                                    Isbn = "9783551790026",
                                    ReleaseDate = new DateOnly(2027, 1, 1),
                                    ListPrice = 7.5m,
                                    Status = VolumeStatus.Wishlist
                                }
                     ],
                     updated.Volumes);

        Assert.Equal(await GetUserIdAsync(), (await GetSeriesAsync(series.Id)).UpdatedBy);
    }

    /// <summary>
    /// The change feed returns the identifiers of assigned covers, and commands that carry no cover keep them
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task CommandsKeepAssignedCovers()
    {
        var createSeries = SyncCommandFactory.CreateSeries();
        var createEdition = SyncCommandFactory.CreateEdition(createSeries.EntityId);
        var createVolume = SyncCommandFactory.CreateVolume(createEdition.EntityId);

        await ApplyAsync(createSeries, createEdition, createVolume);

        var seriesCoverId = await UploadCoverAsync();
        var volumeCoverId = await UploadCoverAsync();

        await UseContextAsync(async context =>
                              {
                                  var series = await context.Series.SingleAsync(TestContext.Current.CancellationToken);
                                  var volume = await context.Volumes.SingleAsync(TestContext.Current.CancellationToken);

                                  series.CoverImageId = seriesCoverId;
                                  volume.CoverImageId = volumeCoverId;

                                  return await context.SaveChangesAsync(TestContext.Current.CancellationToken);
                              });

        var assigned = await GetChangesAsync();

        Assert.Equal(seriesCoverId, Assert.Single(assigned.Series).CoverImageId);
        Assert.Equal(volumeCoverId, Assert.Single(assigned.Volumes).CoverImageId);

        await ApplyAsync(SyncCommandFactory.UpdateSeries(createSeries.EntityId, 2),
                         SyncCommandFactory.UpdateVolume(createVolume.EntityId, 2),
                         SyncCommandFactory.SetStatus(createVolume.EntityId, 3, VolumeStatus.Received));

        var updated = await GetChangesAsync(assigned.Cursor);

        Assert.Equal(seriesCoverId, Assert.Single(updated.Series).CoverImageId);
        Assert.Equal(volumeCoverId, Assert.Single(updated.Volumes).CoverImageId);
    }

    /// <summary>
    /// Deleting a series deletes its editions and volumes and releases their ISBNs
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task DeletingSeriesDeletesEditionsAndVolumes()
    {
        var otherEdition = await CreateEditionAsync(2);
        var series = SyncCommandFactory.CreateSeries();
        var firstEdition = SyncCommandFactory.CreateEdition(series.EntityId);
        var secondEdition = SyncCommandFactory.CreateEdition(series.EntityId);
        var volume = SyncCommandFactory.CreateVolume(firstEdition.EntityId, 1, Isbn);

        await ApplyAsync(series, firstEdition, secondEdition, volume, SyncCommandFactory.DeleteSeries(series.EntityId));

        var changes = await GetChangesAsync();

        Assert.Equal([series.EntityId], GetDeletedIds(changes.Series));
        Assert.Equal(new[] { firstEdition.EntityId, secondEdition.EntityId }.Order(), GetDeletedIds(changes.Editions).Order());
        Assert.Equal([volume.EntityId], GetDeletedIds(changes.Volumes));

        await ApplyAsync(SyncCommandFactory.CreateVolume(otherEdition, 1, Isbn));
    }

    /// <summary>
    /// Deleting an edition deletes its volumes and releases their ISBNs, but keeps the series and its other editions
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task DeletingEditionDeletesVolumes()
    {
        var series = SyncCommandFactory.CreateSeries();
        var edition = SyncCommandFactory.CreateEdition(series.EntityId);
        var otherEdition = SyncCommandFactory.CreateEdition(series.EntityId);
        var volume = SyncCommandFactory.CreateVolume(edition.EntityId, 1, Isbn);
        var otherVolume = SyncCommandFactory.CreateVolume(otherEdition.EntityId);

        await ApplyAsync(series, edition, otherEdition, volume, otherVolume, SyncCommandFactory.DeleteEdition(edition.EntityId));

        var changes = await GetChangesAsync();

        Assert.Empty(GetDeletedIds(changes.Series));
        Assert.Equal([edition.EntityId], GetDeletedIds(changes.Editions));
        Assert.Equal([volume.EntityId], GetDeletedIds(changes.Volumes));

        await ApplyAsync(SyncCommandFactory.UpdateVolume(otherVolume.EntityId, 1, 1, Isbn));
    }

    /// <summary>
    /// The point in time of the receipt is set, kept and cleared together with the status
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task StatusChangeMaintainsReceivedAt()
    {
        var volume = SyncCommandFactory.CreateVolume(await CreateEditionAsync());
        var before = DateTimeOffset.UtcNow;

        await ApplyAsync(volume, SyncCommandFactory.SetStatus(volume.EntityId, 1, VolumeStatus.Received));

        var received = await GetVolumeAsync(volume.EntityId);

        Assert.NotNull(received.ReceivedAt);
        Assert.InRange(received.ReceivedAt.Value, before.AddSeconds(-1), DateTimeOffset.UtcNow.AddSeconds(1));

        await ApplyAsync(SyncCommandFactory.SetStatus(volume.EntityId, 2, VolumeStatus.Received));

        Assert.Equal(received, await GetVolumeAsync(volume.EntityId));

        await ApplyAsync(SyncCommandFactory.SetStatus(volume.EntityId, 2, VolumeStatus.Wishlist));

        Assert.Equal(received with
                              {
                                  Version = 3,
                                  Status = VolumeStatus.Wishlist,
                                  ReceivedAt = null
                              },
                     await GetVolumeAsync(volume.EntityId));
    }

    /// <summary>
    /// A receipt gets the time of the action, which the delivered order item shares. The time is stored in UTC and is never in the future
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task ReceiptUsesTimeOfAction()
    {
        var editionId = await CreateEditionAsync();
        var scanned = SyncCommandFactory.CreateVolume(editionId);
        var changed = SyncCommandFactory.CreateVolume(editionId, 2);
        var future = SyncCommandFactory.CreateVolume(editionId, 3);
        var order = SyncCommandFactory.CreateOrder(SyncCommandFactory.OrderItem(scanned.EntityId),
                                                   SyncCommandFactory.OrderItem(changed.EntityId),
                                                   SyncCommandFactory.OrderItem(future.EntityId));
        var receivedAt = new DateTimeOffset(2026, 11, 2, 10, 15, 30, TimeSpan.FromHours(2));
        var before = DateTimeOffset.UtcNow;

        await ApplyAsync(scanned, changed, future, order);
        await ApplyAsync(SyncCommandFactory.MarkVolumeReceived(scanned.EntityId, 2) with
                                                                                    {
                                                                                        ReceivedAt = receivedAt
                                                                                    },
                         SyncCommandFactory.SetStatus(changed.EntityId, 2, VolumeStatus.Received) with
                                                                                                  {
                                                                                                      ReceivedAt = receivedAt
                                                                                                  },
                         SyncCommandFactory.MarkVolumeReceived(future.EntityId, 2) with
                                                                                   {
                                                                                       ReceivedAt = before.AddDays(1)
                                                                                   });

        foreach (var volumeId in new[] { scanned.EntityId, changed.EntityId })
        {
            var volume = await GetVolumeAsync(volumeId);

            Assert.Equal(receivedAt, volume.ReceivedAt);
            Assert.Equal(TimeSpan.Zero, volume.ReceivedAt?.Offset);
        }

        var limited = (await GetVolumeAsync(future.EntityId)).ReceivedAt;

        Assert.NotNull(limited);
        Assert.InRange(limited.Value, before.AddSeconds(-1), DateTimeOffset.UtcNow.AddSeconds(1));

        var items = (await GetChangesAsync()).OrderItems;

        Assert.Equal([receivedAt, receivedAt, limited], new[] { scanned, changed, future }.Select(volume => items.Single(item => item.VolumeId == volume.EntityId).DeliveredAt));
    }

    /// <summary>
    /// A request without commands is answered without results. The client uses it to find out whether the server refuses a command or something
    /// else refuses every request
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task EmptyRequestIsAnswered()
    {
        Assert.Empty(await SendAsync());
    }

    /// <summary>
    /// The synchronization API requires a signed-in user
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task AnonymousRequestIsRejected()
    {
        using (var client = CreateAnonymousClient())
        {
            using (var response = await client.GetAsync(ChangesPath, TestContext.Current.CancellationToken))
            {
                Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            }

            var request = new SyncCommandsRequest
                          {
                              Commands = [SyncCommandFactory.CreateSeries()]
                          };

            using (var response = await client.PostAsJsonAsync(CommandsPath, request, TestContext.Current.CancellationToken))
            {
                Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            }
        }
    }

    /// <summary>
    /// A malformed request is rejected as a whole without a server error
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task MalformedRequestIsRejected()
    {
        const string ids = "\"commandId\":\"019b0000-0000-7000-8000-000000000001\",\"entityId\":\"019b0000-0000-7000-8000-000000000002\",\"baseVersion\":0";
        const string values = "\"aniListMediaId\":1,\"type\":\"Manga\",\"titleRomaji\":\"Series\"";
        const string validCommand = $"{{\"$type\":\"CreateSeries\",{ids},{values}}}";

        string[] bodies = [
                              "{",
                              string.Empty,
                              "null",
                              "{}",
                              "{\"commands\":null}",
                              "{\"commands\":[null]}",
                              $"{{\"commands\":[{validCommand},null]}}",
                              $"{{\"commands\":[{{{ids},{values}}}]}}",
                              $"{{\"commands\":[{{{ids},{values},\"$type\":\"CreateSeries\"}}]}}",
                              $"{{\"commands\":[{{\"$type\":\"Unknown\",{ids},{values}}}]}}",
                              $"{{\"commands\":[{{\"$type\":\"CreateSeries\",\"entityId\":\"019b0000-0000-7000-8000-000000000002\",\"baseVersion\":0,{values}}}]}}",
                              $"{{\"commands\":[{{\"$type\":\"CreateSeries\",{ids},\"aniListMediaId\":1,\"type\":\"Unknown\",\"titleRomaji\":\"Series\"}}]}}"
                          ];

        foreach (var body in bodies)
        {
            Assert.Equal((body, HttpStatusCode.BadRequest), (body, await PostAsync(body, "application/json")));
        }

        var validBody = $"{{\"commands\":[{validCommand}]}}";

        Assert.Equal(HttpStatusCode.UnsupportedMediaType, await PostAsync(validBody, "text/plain"));
        Assert.Equal(HttpStatusCode.UnsupportedMediaType, await PostAsync(validBody, "application/json", "unknown"));
        Assert.Empty((await GetChangesAsync()).Series);
        Assert.Equal(HttpStatusCode.OK, await PostAsync(validBody, "application/json"));
        Assert.Single((await GetChangesAsync()).Series);
    }

    /// <summary>
    /// Asserts that a command was rejected because the entity or its parent is deleted
    /// </summary>
    /// <param name="result">Result of the command</param>
    private static void AssertDeleted(SyncCommandResult result)
    {
        AssertRejected(SyncCommandError.Deleted, result);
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
    /// Asserts that a warning identifies a command, its versions and its user
    /// </summary>
    /// <param name="warning">Warning</param>
    /// <param name="command">Command</param>
    /// <param name="currentVersion">Expected current version</param>
    /// <param name="userId">Expected user</param>
    private static void AssertWarning(CapturedLogEntry warning, SyncCommand command, long currentVersion, Guid? userId)
    {
        Assert.NotNull(userId);
        Assert.Equal(command.GetType().Name, warning.Properties["CommandType"]);
        Assert.Equal(command.CommandId, warning.Properties["CommandId"]);
        Assert.Equal(command.EntityId, warning.Properties["EntityId"]);
        Assert.Equal(command.BaseVersion, warning.Properties["BaseVersion"]);
        Assert.Equal(currentVersion, warning.Properties["CurrentVersion"]);
        Assert.Equal(userId, warning.Properties["UserId"]);
    }

    /// <summary>
    /// Gets the identifiers of the deleted entities
    /// </summary>
    /// <param name="entities">Entities</param>
    /// <returns>The identifiers</returns>
    private static IEnumerable<Guid> GetDeletedIds(IEnumerable<SyncEntityDto> entities)
    {
        return entities.Where(entity => entity.IsDeleted)
                       .Select(entity => entity.Id);
    }

    /// <summary>
    /// Gets the warnings written while executing commands
    /// </summary>
    /// <returns>The warnings</returns>
    private List<CapturedLogEntry> GetWarnings()
    {
        return Factory.Logs
                      .Entries
                      .Where(entry => entry.Category == typeof(SyncCommandExecutor).FullName && entry.Level == LogLevel.Warning)
                      .ToList();
    }

    /// <summary>
    /// Sends a raw body to the commands endpoint
    /// </summary>
    /// <param name="body">Body</param>
    /// <param name="mediaType">Media type of the body</param>
    /// <param name="charset">Charset named by the content type; the body itself is always encoded as UTF-8</param>
    /// <returns>The status code of the response</returns>
    private async Task<HttpStatusCode> PostAsync(string body, string mediaType, string charset = "utf-8")
    {
        using (var content = new StringContent(body, Encoding.UTF8, mediaType))
        {
            Assert.NotNull(content.Headers.ContentType);

            content.Headers.ContentType.CharSet = charset;

            using (var response = await Client.PostAsync(CommandsPath, content, TestContext.Current.CancellationToken))
            {
                return response.StatusCode;
            }
        }
    }

    /// <summary>
    /// Gets the identifier of the only user
    /// </summary>
    /// <returns>The identifier</returns>
    private Task<Guid> GetUserIdAsync()
    {
        return UseContextAsync(context => context.AppUsers
                                                 .Select(user => user.Id)
                                                 .SingleAsync(TestContext.Current.CancellationToken));
    }

    /// <summary>
    /// Uploads a cover with a new identifier
    /// </summary>
    /// <returns>The identifier of the cover</returns>
    private async Task<Guid> UploadCoverAsync()
    {
        var id = Guid.CreateVersion7();

        using (var content = new ByteArrayContent(CoverTestImages.CreatePng()))
        {
            content.Headers.ContentType = new MediaTypeHeaderValue("image/png");

            using (var response = await Client.PutAsync($"/api/covers/{id}", content, TestContext.Current.CancellationToken))
            {
                Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            }
        }

        return id;
    }

    /// <summary>
    /// Creates a series with an edition
    /// </summary>
    /// <param name="aniListMediaId">Identifier of the medium on AniList</param>
    /// <returns>The identifier of the edition</returns>
    private async Task<Guid> CreateEditionAsync(int aniListMediaId = 1)
    {
        var series = SyncCommandFactory.CreateSeries(aniListMediaId);
        var edition = SyncCommandFactory.CreateEdition(series.EntityId);

        await ApplyAsync(series, edition);

        return edition.EntityId;
    }

    /// <summary>
    /// Gets a stored series, including a deleted one
    /// </summary>
    /// <param name="id">Identifier of the series</param>
    /// <returns>The series</returns>
    private Task<Series> GetSeriesAsync(Guid id)
    {
        return UseContextAsync(context => context.Series
                                                 .IgnoreQueryFilters([TsundokuDbContext.SoftDeleteFilter])
                                                 .SingleAsync(series => series.Id == id, TestContext.Current.CancellationToken));
    }

    /// <summary>
    /// Gets a volume from the change feed
    /// </summary>
    /// <param name="id">Identifier of the volume</param>
    /// <returns>The volume</returns>
    private async Task<VolumeDto> GetVolumeAsync(Guid id)
    {
        return (await GetChangesAsync()).Volumes.Single(volume => volume.Id == id);
    }

    /// <summary>
    /// Counts the records of a command
    /// </summary>
    /// <param name="command">Command</param>
    /// <returns>The number of records</returns>
    private Task<int> CountLogEntriesAsync(SyncCommand command)
    {
        return UseContextAsync(context => context.CommandLogs.CountAsync(entry => entry.CommandId == command.CommandId, TestContext.Current.CancellationToken));
    }

    #endregion // Methods
}