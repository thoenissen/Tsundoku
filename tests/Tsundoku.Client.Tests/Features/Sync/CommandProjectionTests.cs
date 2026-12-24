using Tsundoku.Client.Features.Sync;
using Tsundoku.Shared.Features.Orders;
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
                                  .Where(command => command is not (CreateSeriesCommand or CreateEditionCommand or CreateVolumeCommand or CreateOrderCommand or AddOrderItemCommand))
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
    }

    #endregion // Methods
}