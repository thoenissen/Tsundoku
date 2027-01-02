using Tsundoku.Client.Features.Sync;
using Tsundoku.Shared.Features.Orders;
using Tsundoku.Shared.Features.Progress;
using Tsundoku.Shared.Features.Scan;
using Tsundoku.Shared.Features.Series;
using Tsundoku.Shared.Features.Sync;
using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Client.Tests.Features.Sync;

/// <summary>
/// Tests how commands change the entities of the client
/// </summary>
public sealed class CommandProjectionTests
{
    #region Fields

    /// <summary>
    /// Point in time of the dispatch
    /// </summary>
    private static readonly DateTimeOffset _dispatchedAt = new(2026, 12, 20, 9, 30, 0, TimeSpan.Zero);

    /// <summary>
    /// Entities changed by the commands
    /// </summary>
    private readonly CollectionState _state = new();

    /// <summary>
    /// Existing series
    /// </summary>
    private readonly SeriesDto _series;

    /// <summary>
    /// Existing edition of <see cref="_series"/>
    /// </summary>
    private readonly EditionDto _edition;

    /// <summary>
    /// Existing volume of <see cref="_edition"/> with an ISBN
    /// </summary>
    private readonly VolumeDto _volume;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="CommandProjectionTests"/> class
    /// </summary>
    public CommandProjectionTests()
    {
        _series = SyncTestData.CreateSeries();
        _edition = SyncTestData.CreateEdition(_series);
        _volume = SyncTestData.CreateVolume(_edition, 1, SyncTestData.Isbn);

        _state.Series.Add(_series.Id, _series);
        _state.Editions.Add(_edition.Id, _edition);
        _state.Volumes.Add(_volume.Id, _volume);
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// Every command type is supported
    /// </summary>
    [Fact]
    public void EveryCommandTypeIsSupported()
    {
        Assert.All(SyncTestData.CreateCommandsOfEveryType(), Apply);
    }

    /// <summary>
    /// Creating entities takes over every value and starts with the first version
    /// </summary>
    [Fact]
    public void CreateAddsEntities()
    {
        var createSeries = GetCommand<CreateSeriesCommand>();

        var createEdition = GetCommand<CreateEditionCommand>() with
                                                               {
                                                                   SeriesId = createSeries.EntityId
                                                               };

        var createVolume = GetCommand<CreateVolumeCommand>() with
                                                             {
                                                                 EditionId = createEdition.EntityId,
                                                                 Isbn = "9783551790026"
                                                             };

        Apply(createSeries);
        Apply(createEdition);
        Apply(createVolume);

        Assert.NotNull(createSeries.CoverImageId);

        Assert.Equal(new SeriesDto
                     {
                         Id = createSeries.EntityId,
                         Version = 1,
                         AniListMediaId = 30002,
                         Type = SeriesType.LightNovel,
                         TitleRomaji = "Romaji",
                         TitleEnglish = "English",
                         TitleNative = "Native",
                         CoverImageId = createSeries.CoverImageId,
                         AniListVolumeCount = 12,
                         PublicationStatus = PublicationStatus.Hiatus
                     },
                     _state.Series[createSeries.EntityId]);
        Assert.Equal(new EditionDto
                     {
                         Id = createEdition.EntityId,
                         Version = 1,
                         SeriesId = createSeries.EntityId,
                         Name = "Edition",
                         Language = EditionLanguage.En,
                         Publisher = "Publisher",
                         IsSpecialEdition = true
                     },
                     _state.Editions[createEdition.EntityId]);
        Assert.Equal(new VolumeDto
                     {
                         Id = createVolume.EntityId,
                         Version = 1,
                         EditionId = createEdition.EntityId,
                         Number = 2.5m,
                         Label = "Label",
                         Isbn = "9783551790026",
                         ReleaseDate = new DateOnly(2026, 12, 15),
                         ListPrice = 12.99m,
                         Status = VolumeStatus.NotOwned
                     },
                     _state.Volumes[createVolume.EntityId]);
    }

    /// <summary>
    /// Creating an entity that already exists, possibly as a deleted one, has no effect
    /// </summary>
    [Fact]
    public void CreateOfExistingEntityHasNoEffect()
    {
        _state.Volumes[_volume.Id] = _volume with
                                             {
                                                 IsDeleted = true
                                             };

        AssertNoEffect(GetCommand<CreateSeriesCommand>() with
                                                         {
                                                             EntityId = _series.Id
                                                         });
        AssertNoEffect(GetCommand<CreateEditionCommand>() with
                                                          {
                                                              EntityId = _edition.Id,
                                                              SeriesId = _series.Id
                                                          });
        AssertNoEffect(GetCommand<CreateVolumeCommand>() with
                                                         {
                                                             EntityId = _volume.Id,
                                                             EditionId = _edition.Id
                                                         });
    }

    /// <summary>
    /// Creating an entity below a missing or deleted parent has no effect
    /// </summary>
    [Fact]
    public void CreateBelowUnavailableParentHasNoEffect()
    {
        AssertNoEffect(GetCommand<CreateEditionCommand>());
        AssertNoEffect(GetCommand<CreateVolumeCommand>() with
                                                         {
                                                             Isbn = null
                                                         });

        Apply(CreateDeleteSeriesCommand());

        AssertNoEffect(GetCommand<CreateEditionCommand>() with
                                                          {
                                                              SeriesId = _series.Id
                                                          });
        AssertNoEffect(GetCommand<CreateVolumeCommand>() with
                                                         {
                                                             EditionId = _edition.Id,
                                                             Isbn = null
                                                         });
    }

    /// <summary>
    /// Commands with an AniList identifier or ISBN of another entity have no effect until that entity is deleted
    /// </summary>
    [Fact]
    public void DuplicatesHaveNoEffect()
    {
        var createSeries = GetCommand<CreateSeriesCommand>() with
                                                             {
                                                                 AniListMediaId = _series.AniListMediaId
                                                             };

        var createVolume = GetCommand<CreateVolumeCommand>() with
                                                             {
                                                                 EditionId = _edition.Id,
                                                                 Isbn = null
                                                             };

        var updateVolume = GetCommand<UpdateVolumeCommand>() with
                                                             {
                                                                 EntityId = createVolume.EntityId
                                                             };

        AssertNoEffect(createSeries);
        AssertNoEffect(createVolume with
                                    {
                                        Isbn = _volume.Isbn
                                    });

        Apply(createVolume);

        AssertNoEffect(updateVolume);

        Apply(new DeleteVolumeCommand
              {
                  EntityId = _volume.Id,
                  BaseVersion = 1
              });
        Apply(updateVolume);

        Assert.Equal(_volume.Isbn, _state.Volumes[createVolume.EntityId].Isbn);

        Apply(CreateDeleteSeriesCommand());
        Apply(createSeries);

        Assert.True(_state.Series.ContainsKey(createSeries.EntityId));
    }

    /// <summary>
    /// Updates replace the editable values and raise the version
    /// </summary>
    [Fact]
    public void UpdateReplacesValues()
    {
        Apply(GetCommand<UpdateSeriesCommand>() with
                                                {
                                                    EntityId = _series.Id
                                                });
        Apply(GetCommand<UpdateEditionCommand>() with
                                                 {
                                                     EntityId = _edition.Id
                                                 });
        Apply(GetCommand<UpdateVolumeCommand>() with
                                                {
                                                    EntityId = _volume.Id
                                                });

        Assert.Equal(_series with
                             {
                                 Version = 2,
                                 Type = SeriesType.LightNovel,
                                 TitleRomaji = "Romaji",
                                 TitleEnglish = "English",
                                 TitleNative = "Native",
                                 AniListVolumeCount = 12,
                                 PublicationStatus = PublicationStatus.Hiatus
                             },
                     _state.Series[_series.Id]);
        Assert.Equal(_edition with
                              {
                                  Version = 2,
                                  Name = "Edition",
                                  Language = EditionLanguage.En,
                                  Publisher = "Publisher",
                                  IsSpecialEdition = true
                              },
                     _state.Editions[_edition.Id]);
        Assert.Equal(_volume with
                             {
                                 Version = 2,
                                 Number = 2.5m,
                                 Label = "Label",
                                 ReleaseDate = new DateOnly(2026, 12, 15),
                                 ListPrice = 12.99m
                             },
                     _state.Volumes[_volume.Id]);
    }

    /// <summary>
    /// Commands carry no cover and keep the assigned one
    /// </summary>
    [Fact]
    public void ChangesKeepCover()
    {
        var coverImageId = Guid.CreateVersion7();

        _state.Series[_series.Id] = _series with
                                            {
                                                CoverImageId = coverImageId
                                            };
        _state.Volumes[_volume.Id] = _volume with
                                             {
                                                 CoverImageId = coverImageId
                                             };

        Apply(GetCommand<UpdateSeriesCommand>() with
                                                {
                                                    EntityId = _series.Id
                                                });
        Apply(GetCommand<UpdateVolumeCommand>() with
                                                {
                                                    EntityId = _volume.Id
                                                });
        Apply(SyncTestData.CreateStatusCommand(_volume, VolumeStatus.Received));

        Assert.Equal((2, coverImageId), (_state.Series[_series.Id].Version, _state.Series[_series.Id].CoverImageId));
        Assert.Equal((3, coverImageId), (_state.Volumes[_volume.Id].Version, _state.Volumes[_volume.Id].CoverImageId));
    }

    /// <summary>
    /// The cover of a volume is assigned, replaced and removed without changing its other values
    /// </summary>
    [Fact]
    public void CoverIsAssignedReplacedAndRemoved()
    {
        var version = _volume.Version;

        foreach (var coverImageId in new Guid?[] { Guid.CreateVersion7(), Guid.CreateVersion7(), null })
        {
            var command = new SetVolumeCoverCommand
                          {
                              EntityId = _volume.Id,
                              BaseVersion = version,
                              CoverImageId = coverImageId
                          };

            Apply(command);

            version++;

            Assert.Equal(_volume with
                                 {
                                     Version = version,
                                     CoverImageId = coverImageId
                                 },
                         _state.Volumes[_volume.Id]);

            AssertNoEffect(command);
        }
    }

    /// <summary>
    /// The cover of a series is assigned, replaced and removed without changing its other values
    /// </summary>
    [Fact]
    public void SeriesCoverIsAssignedReplacedAndRemoved()
    {
        var version = _series.Version;

        foreach (var coverImageId in new Guid?[] { Guid.CreateVersion7(), Guid.CreateVersion7(), null })
        {
            var command = new SetSeriesCoverCommand
                          {
                              EntityId = _series.Id,
                              BaseVersion = version,
                              CoverImageId = coverImageId
                          };

            Apply(command);

            version++;

            Assert.Equal(_series with
                                 {
                                     Version = version,
                                     CoverImageId = coverImageId
                                 },
                         _state.Series[_series.Id]);

            AssertNoEffect(command);
        }
    }

    /// <summary>
    /// A command that keeps all values does not raise the version
    /// </summary>
    [Fact]
    public void UnchangedValuesKeepVersion()
    {
        AssertNoEffect(SyncTestData.CreateStatusCommand(_volume, _volume.Status));
        AssertNoEffect(new UpdateVolumeCommand
                       {
                           EntityId = _volume.Id,
                           BaseVersion = 1,
                           Number = 1.0m,
                           Isbn = _volume.Isbn
                       });
    }

    /// <summary>
    /// A receipt uses the time of the command instead of the one of the dispatch, if it carries one
    /// </summary>
    /// <param name="isStatusCommand">Whether the receipt is a change of the status instead of a scan</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ReceiptUsesTimeOfCommand(bool isStatusCommand)
    {
        var receivedAt = _dispatchedAt.AddHours(-1);

        Apply(isStatusCommand
                  ? SyncTestData.CreateStatusCommand(_volume, VolumeStatus.Received) with
                                                                                     {
                                                                                         ReceivedAt = receivedAt
                                                                                     }
                  : new MarkVolumeReceivedCommand
                    {
                        EntityId = _volume.Id,
                        BaseVersion = 1,
                        ReceivedAt = receivedAt
                    });

        Assert.Equal(receivedAt, _state.Volumes[_volume.Id].ReceivedAt);
    }

    /// <summary>
    /// Changing the status maintains the point in time of the receipt
    /// </summary>
    [Fact]
    public void StatusChangeMaintainsReceivedAt()
    {
        Apply(SyncTestData.CreateStatusCommand(_volume, VolumeStatus.Received));

        Assert.Equal(_volume with
                             {
                                 Version = 2,
                                 Status = VolumeStatus.Received,
                                 ReceivedAt = _dispatchedAt
                             },
                     _state.Volumes[_volume.Id]);

        Apply(SyncTestData.CreateStatusCommand(_volume, VolumeStatus.Wishlist));

        Assert.Equal(_volume with
                             {
                                 Version = 3,
                                 Status = VolumeStatus.Wishlist
                             },
                     _state.Volumes[_volume.Id]);
    }

    /// <summary>
    /// A manual read state is created, changed, removed and set again, which then needs a new identifier
    /// </summary>
    [Fact]
    public void ReadOverrideIsSetChangedAndRemoved()
    {
        var userId = Guid.CreateVersion7();
        var create = CreateReadOverrideCommand(userId, true);
        var expected = SyncTestData.CreateReadOverride(userId, _volume.Id) with
                                                                           {
                                                                               Id = create.EntityId
                                                                           };

        AssertNoEffect(CreateReadOverrideCommand(userId, null));

        Apply(create);

        Assert.Equal(expected, Assert.Single(_state.VolumeReadOverrides).Value);
        Assert.Equal(_volume, _state.Volumes[_volume.Id]);
        AssertNoEffect(CreateReadOverrideCommand(userId, true));

        // The identifier of a second device is ignored, because a user has only one read state per volume.
        Apply(CreateReadOverrideCommand(userId, false));

        Assert.Equal(expected with
                              {
                                  Version = 2,
                                  IsRead = false
                              },
                     Assert.Single(_state.VolumeReadOverrides).Value);

        Apply(CreateReadOverrideCommand(userId, null));

        Assert.Equal((3, true), (_state.VolumeReadOverrides[create.EntityId].Version, _state.VolumeReadOverrides[create.EntityId].IsDeleted));
        AssertNoEffect(create);

        var again = CreateReadOverrideCommand(userId, true);

        Apply(again);

        Assert.Equal((1, false), (_state.VolumeReadOverrides[again.EntityId].Version, _state.VolumeReadOverrides[again.EntityId].IsDeleted));
    }

    /// <summary>
    /// A user does not change the manual read state of another one
    /// </summary>
    [Fact]
    public void ReadOverrideOfOtherUserStays()
    {
        var other = AddReadOverride(_volume.Id);

        Apply(CreateReadOverrideCommand(Guid.CreateVersion7(), false));
        Apply(CreateReadOverrideCommand(Guid.CreateVersion7(), null));

        Assert.Equal(2, _state.VolumeReadOverrides.Count);
        Assert.Equal(other, _state.VolumeReadOverrides[other.Id]);
    }

    /// <summary>
    /// The read state of a deleted or unknown volume cannot be set
    /// </summary>
    [Fact]
    public void ReadOverrideOfUnavailableVolumeHasNoEffect()
    {
        AssertNoEffect(CreateReadOverrideCommand(Guid.CreateVersion7(), true) with
                                                                              {
                                                                                  VolumeId = Guid.CreateVersion7()
                                                                              });

        Apply(CreateDeleteSeriesCommand());

        AssertNoEffect(CreateReadOverrideCommand(Guid.CreateVersion7(), true));
    }

    /// <summary>
    /// Deleting a volume, alone or with its edition or series, deletes the manual read states of all users for it, but not the ones for other volumes
    /// </summary>
    /// <param name="type">Type of the deleting command</param>
    [Theory]
    [InlineData(nameof(DeleteVolumeCommand))]
    [InlineData(nameof(DeleteEditionCommand))]
    [InlineData(nameof(DeleteSeriesCommand))]
    public void DeletingVolumeDeletesReadOverrides(string type)
    {
        var otherVolume = SyncTestData.CreateVolume(AddOtherSeries());

        _state.Volumes.Add(otherVolume.Id, otherVolume);

        VolumeReadOverrideDto[] deleted = [AddReadOverride(_volume.Id), AddReadOverride(_volume.Id)];
        var other = AddReadOverride(otherVolume.Id);

        Apply(type switch
              {
                  nameof(DeleteVolumeCommand) => new DeleteVolumeCommand
                                                 {
                                                     EntityId = _volume.Id,
                                                     BaseVersion = 1
                                                 },
                  nameof(DeleteEditionCommand) => new DeleteEditionCommand
                                                  {
                                                      EntityId = _edition.Id,
                                                      BaseVersion = 1
                                                  },
                  _ => CreateDeleteSeriesCommand()
              });

        Assert.All(deleted, entry => Assert.Equal((2, true), (_state.VolumeReadOverrides[entry.Id].Version, _state.VolumeReadOverrides[entry.Id].IsDeleted)));
        Assert.Equal(other, _state.VolumeReadOverrides[other.Id]);
    }

    /// <summary>
    /// Deleting a series deletes its editions and volumes, but nothing else
    /// </summary>
    [Fact]
    public void DeletingSeriesDeletesEditionsAndVolumes()
    {
        var other = AddOtherSeries();

        Apply(CreateDeleteSeriesCommand());

        Assert.Equal(_series with
                             {
                                 Version = 2,
                                 IsDeleted = true
                             },
                     _state.Series[_series.Id]);
        Assert.Equal(_edition with
                              {
                                  Version = 2,
                                  IsDeleted = true
                              },
                     _state.Editions[_edition.Id]);
        Assert.Equal(_volume with
                             {
                                 Version = 2,
                                 IsDeleted = true
                             },
                     _state.Volumes[_volume.Id]);
        Assert.False(_state.Series[other.SeriesId].IsDeleted);
        Assert.False(_state.Editions[other.Id].IsDeleted);
    }

    /// <summary>
    /// Deleting an edition deletes its volumes, but neither its series nor other editions
    /// </summary>
    [Fact]
    public void DeletingEditionDeletesVolumes()
    {
        var other = SyncTestData.CreateEdition(_series);
        var otherVolume = SyncTestData.CreateVolume(other);

        _state.Editions.Add(other.Id, other);
        _state.Volumes.Add(otherVolume.Id, otherVolume);

        Apply(new DeleteEditionCommand
              {
                  EntityId = _edition.Id,
                  BaseVersion = 1
              });

        Assert.True(_state.Editions[_edition.Id].IsDeleted);
        Assert.True(_state.Volumes[_volume.Id].IsDeleted);
        Assert.Equal(_series, _state.Series[_series.Id]);
        Assert.Equal(other, _state.Editions[other.Id]);
        Assert.Equal(otherVolume, _state.Volumes[otherVolume.Id]);
    }

    /// <summary>
    /// Commands for unknown and deleted entities have no effect
    /// </summary>
    [Fact]
    public void CommandsForUnavailableEntitiesHaveNoEffect()
    {
        var changes = SyncTestData.CreateCommandsOfEveryType()
                                  .Where(command => command is not (CreateSeriesCommand or CreateEditionCommand or CreateVolumeCommand or CreateOrderCommand or AddOrderItemCommand or CreateUnresolvedScanCommand))
                                  .ToList();

        var order = SyncTestData.CreateOrder();
        var item = SyncTestData.CreateOrderItem(order.Id, _volume.Id);

        _state.Orders.Add(order.Id, order);
        _state.OrderItems.Add(item.Id, item);

        Assert.All(changes, AssertNoEffect);

        Apply(CreateDeleteSeriesCommand());

        _state.Orders[order.Id] = order with
                                        {
                                            IsDeleted = true
                                        };

        foreach (var command in changes)
        {
            AssertNoEffect(command with
                                   {
                                       EntityId = _series.Id
                                   });
            AssertNoEffect(command with
                                   {
                                       EntityId = _edition.Id
                                   });
            AssertNoEffect(command with
                                   {
                                       EntityId = _volume.Id
                                   });
            AssertNoEffect(command with
                                   {
                                       EntityId = order.Id
                                   });
            AssertNoEffect(command with
                                   {
                                       EntityId = item.Id
                                   });
        }
    }

    /// <summary>
    /// An unresolved scan is added once and resolved by the volume that has its ISBN
    /// </summary>
    [Fact]
    public void UnresolvedScanIsCreatedAndResolved()
    {
        const string otherIsbn = "9783551756367";

        var create = GetCommand<CreateUnresolvedScanCommand>() with
                                                               {
                                                                   Isbn = otherIsbn
                                                               };

        Apply(create);

        Assert.Equal(new UnresolvedScanDto
                     {
                         Id = create.EntityId,
                         Version = 1,
                         Isbn = create.Isbn,
                         ScannedAt = create.ScannedAt
                     },
                     Assert.Single(_state.UnresolvedScans.Values));
        AssertNoEffect(create with
                              {
                                  CommandId = Guid.CreateVersion7()
                              });

        var resolve = new ResolveUnresolvedScanCommand
                      {
                          EntityId = create.EntityId,
                          BaseVersion = 1,
                          VolumeId = _volume.Id
                      };

        // The scan stays open if the assignment of the ISBN before it was rejected.
        AssertNoEffect(resolve);

        _state.Volumes[_volume.Id] = _volume with
                                             {
                                                 Isbn = otherIsbn
                                             };

        Apply(resolve);

        Assert.Equal((_volume.Id, 2, false), (_state.UnresolvedScans[create.EntityId].ResolvedVolumeId, _state.UnresolvedScans[create.EntityId].Version, _state.UnresolvedScans[create.EntityId].IsDeleted));
    }

    /// <summary>
    /// A dismissed scan is deleted and can neither be dismissed again nor resolved, and a missing volume resolves nothing
    /// </summary>
    [Fact]
    public void UnresolvedScanIsDismissed()
    {
        var create = GetCommand<CreateUnresolvedScanCommand>();
        var dismiss = new DismissUnresolvedScanCommand
                      {
                          EntityId = create.EntityId,
                          BaseVersion = 1
                      };
        var resolve = new ResolveUnresolvedScanCommand
                      {
                          EntityId = create.EntityId,
                          BaseVersion = 1,
                          VolumeId = Guid.CreateVersion7()
                      };

        Apply(create);
        AssertNoEffect(resolve);
        Apply(dismiss);

        Assert.Equal((2, true), (_state.UnresolvedScans[create.EntityId].Version, _state.UnresolvedScans[create.EntityId].IsDeleted));
        AssertNoEffect(dismiss);
        AssertNoEffect(resolve with
                               {
                                   VolumeId = _volume.Id
                               });
    }

    /// <summary>
    /// Gets a command of a type
    /// </summary>
    /// <typeparam name="TCommand">Type of the command</typeparam>
    /// <returns>The command</returns>
    private static TCommand GetCommand<TCommand>()
        where TCommand : SyncCommand
    {
        return SyncTestData.CreateCommandsOfEveryType()
                           .OfType<TCommand>()
                           .Single();
    }

    /// <summary>
    /// Creates the command deleting the existing series
    /// </summary>
    /// <returns>The command</returns>
    private DeleteSeriesCommand CreateDeleteSeriesCommand()
    {
        return new DeleteSeriesCommand
               {
                   EntityId = _series.Id,
                   BaseVersion = 1
               };
    }

    /// <summary>
    /// Adds another series with an edition
    /// </summary>
    /// <returns>The edition</returns>
    private EditionDto AddOtherSeries()
    {
        var series = SyncTestData.CreateSeries(2);
        var edition = SyncTestData.CreateEdition(series);

        _state.Series.Add(series.Id, series);
        _state.Editions.Add(edition.Id, edition);

        return edition;
    }

    /// <summary>
    /// Creates a command that sets or removes the manual read state for <see cref="_volume"/>
    /// </summary>
    /// <param name="userId">Identifier of the user</param>
    /// <param name="isRead">Whether the user has read the volume</param>
    /// <returns>The command with a new identifier of the read state</returns>
    private SetVolumeReadOverrideCommand CreateReadOverrideCommand(Guid userId, bool? isRead)
    {
        return new SetVolumeReadOverrideCommand
               {
                   EntityId = Guid.CreateVersion7(),
                   BaseVersion = 0,
                   UserId = userId,
                   VolumeId = _volume.Id,
                   IsRead = isRead
               };
    }

    /// <summary>
    /// Adds the manual read state of another user
    /// </summary>
    /// <param name="volumeId">Identifier of the volume</param>
    /// <returns>The manual read state</returns>
    private VolumeReadOverrideDto AddReadOverride(Guid volumeId)
    {
        var readOverride = SyncTestData.CreateReadOverride(Guid.CreateVersion7(), volumeId);

        _state.VolumeReadOverrides.Add(readOverride.Id, readOverride);

        return readOverride;
    }

    /// <summary>
    /// Applies a command to the entities
    /// </summary>
    /// <param name="command">Command</param>
    private void Apply(SyncCommand command)
    {
        CommandProjection.Apply(_state, command, _dispatchedAt);
    }

    /// <summary>
    /// Asserts that a command changes no entity
    /// </summary>
    /// <param name="command">Command</param>
    private void AssertNoEffect(SyncCommand command)
    {
        var before = new CollectionState(_state);

        Apply(command);

        Assert.Equal(before.Series, _state.Series);
        Assert.Equal(before.Editions, _state.Editions);
        Assert.Equal(before.Volumes, _state.Volumes);
        Assert.Equal(before.Orders, _state.Orders);
        Assert.Equal(before.OrderItems, _state.OrderItems);
        Assert.Equal(before.VolumeReadOverrides, _state.VolumeReadOverrides);
        Assert.Equal(before.UnresolvedScans, _state.UnresolvedScans);
    }

    #endregion // Methods
}