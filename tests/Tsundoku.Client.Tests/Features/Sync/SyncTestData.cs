using Tsundoku.Shared.Features.Account;
using Tsundoku.Shared.Features.Orders;
using Tsundoku.Shared.Features.Progress;
using Tsundoku.Shared.Features.Scan;
using Tsundoku.Shared.Features.Series;
using Tsundoku.Shared.Features.Sync;
using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Client.Tests.Features.Sync;

/// <summary>
/// Creates entities, commands and responses for the tests of the client data layer
/// </summary>
public static class SyncTestData
{
    #region Constants

    /// <summary>
    /// Valid ISBN
    /// </summary>
    public const string Isbn = "9783551790019";

    /// <summary>
    /// Time zone configured on the server unless a test chooses another one
    /// </summary>
    public const string TimeZone = "Europe/Berlin";

    /// <summary>
    /// Identifier of the database of the server
    /// </summary>
    public const string DatabaseId = "1-2";

    #endregion // Constants

    #region Methods

    /// <summary>
    /// Creates a series
    /// </summary>
    /// <param name="aniListMediaId">Identifier of the medium on AniList</param>
    /// <returns>The series</returns>
    public static SeriesDto CreateSeries(int aniListMediaId = 1)
    {
        return new SeriesDto
               {
                   Id = Guid.CreateVersion7(),
                   Version = 1,
                   AniListMediaId = aniListMediaId,
                   Type = SeriesType.Manga,
                   TitleRomaji = "Series"
               };
    }

    /// <summary>
    /// Creates an edition
    /// </summary>
    /// <param name="series">Series the edition belongs to</param>
    /// <returns>The edition</returns>
    public static EditionDto CreateEdition(SeriesDto series)
    {
        return new EditionDto
               {
                   Id = Guid.CreateVersion7(),
                   Version = 1,
                   SeriesId = series.Id,
                   Name = "Edition",
                   Language = EditionLanguage.De
               };
    }

    /// <summary>
    /// Creates a volume
    /// </summary>
    /// <param name="edition">Edition the volume belongs to</param>
    /// <param name="number">Number of the volume</param>
    /// <param name="isbn">ISBN of the volume</param>
    /// <returns>The volume</returns>
    public static VolumeDto CreateVolume(EditionDto edition, decimal number = 1, string? isbn = null)
    {
        return new VolumeDto
               {
                   Id = Guid.CreateVersion7(),
                   Version = 1,
                   EditionId = edition.Id,
                   Number = number,
                   Isbn = isbn,
                   Status = VolumeStatus.NotOwned
               };
    }

    /// <summary>
    /// Creates an order
    /// </summary>
    /// <returns>The order</returns>
    public static OrderDto CreateOrder()
    {
        return new OrderDto
               {
                   Id = Guid.CreateVersion7(),
                   Version = 1,
                   Shop = "Shop",
                   OrderDate = new DateOnly(2026, 12, 1)
               };
    }

    /// <summary>
    /// Creates an open order item
    /// </summary>
    /// <param name="orderId">Identifier of the order the item belongs to</param>
    /// <param name="volumeId">Identifier of the ordered volume</param>
    /// <param name="id">Identifier of the item, or <see langword="null"/> to generate one</param>
    /// <returns>The item</returns>
    public static OrderItemDto CreateOrderItem(Guid orderId, Guid volumeId, Guid? id = null)
    {
        return new OrderItemDto
               {
                   Id = id ?? Guid.CreateVersion7(),
                   Version = 1,
                   OrderId = orderId,
                   VolumeId = volumeId
               };
    }

    /// <summary>
    /// Creates the reading progress of a user
    /// </summary>
    /// <param name="userId">Identifier of the user</param>
    /// <param name="aniListMediaId">Identifier of the medium on AniList</param>
    /// <returns>The reading progress</returns>
    public static ReadingProgressDto CreateReadingProgress(Guid userId, int aniListMediaId = 1)
    {
        return new ReadingProgressDto
               {
                   Id = Guid.CreateVersion7(),
                   Version = 1,
                   UserId = userId,
                   AniListMediaId = aniListMediaId,
                   ProgressVolumes = 2,
                   ProgressChapters = 14,
                   ListStatus = ReadingListStatus.Current
               };
    }

    /// <summary>
    /// Creates a user
    /// </summary>
    /// <param name="displayName">Name of the user</param>
    /// <param name="day">Day of the creation, which decides about the order of the users</param>
    /// <returns>The user without an avatar</returns>
    public static UserDto CreateUser(string displayName, int day = 1)
    {
        return new UserDto
               {
                   Id = Guid.CreateVersion7(DateTimeOffset.UnixEpoch.AddDays(day)),
                   Version = 1,
                   DisplayName = displayName
               };
    }

    /// <summary>
    /// Creates a manual read state
    /// </summary>
    /// <param name="userId">Identifier of the user</param>
    /// <param name="volumeId">Identifier of the volume</param>
    /// <param name="isRead">Whether the user has read the volume</param>
    /// <returns>The manual read state</returns>
    public static VolumeReadOverrideDto CreateReadOverride(Guid userId, Guid volumeId, bool isRead = true)
    {
        return new VolumeReadOverrideDto
               {
                   Id = Guid.CreateVersion7(),
                   Version = 1,
                   UserId = userId,
                   VolumeId = volumeId,
                   IsRead = isRead
               };
    }

    /// <summary>
    /// Creates an open unresolved scan
    /// </summary>
    /// <param name="isbn">Scanned ISBN</param>
    /// <param name="day">Day of the scan in December 2026</param>
    /// <returns>The scan</returns>
    public static UnresolvedScanDto CreateUnresolvedScan(string isbn = Isbn, int day = 1)
    {
        return new UnresolvedScanDto
               {
                   Id = Guid.CreateVersion7(),
                   Version = 1,
                   Isbn = isbn,
                   ScannedAt = new DateTimeOffset(2026, 12, day, 12, 0, 0, TimeSpan.Zero)
               };
    }

    /// <summary>
    /// Creates a response of the change feed that contains only changes
    /// </summary>
    /// <param name="cursor">New cursor</param>
    /// <param name="entities">Changed entities</param>
    /// <returns>The response</returns>
    public static SyncChangesResponse CreateChanges(long cursor, params SyncEntityDto[] entities)
    {
        return CreateChangesInTimeZone(TimeZone, cursor, entities);
    }

    /// <summary>
    /// Creates a response of the change feed that contains the whole collection
    /// </summary>
    /// <param name="cursor">New cursor</param>
    /// <param name="entities">All entities</param>
    /// <returns>The response</returns>
    public static SyncChangesResponse CreateCompleteChanges(long cursor, params SyncEntityDto[] entities)
    {
        return CreateChanges(cursor, entities) with
                                               {
                                                   IsComplete = true
                                               };
    }

    /// <summary>
    /// Creates a response of the change feed of a server with another time zone
    /// </summary>
    /// <param name="timeZone">Configured time zone</param>
    /// <param name="cursor">New cursor</param>
    /// <param name="entities">Changed entities</param>
    /// <returns>The response</returns>
    public static SyncChangesResponse CreateChangesInTimeZone(string timeZone, long cursor, params SyncEntityDto[] entities)
    {
        return new SyncChangesResponse
               {
                   Series = entities.OfType<SeriesDto>().ToList(),
                   Editions = entities.OfType<EditionDto>().ToList(),
                   Volumes = entities.OfType<VolumeDto>().ToList(),
                   Orders = entities.OfType<OrderDto>().ToList(),
                   OrderItems = entities.OfType<OrderItemDto>().ToList(),
                   ReadingProgress = entities.OfType<ReadingProgressDto>().ToList(),
                   VolumeReadOverrides = entities.OfType<VolumeReadOverrideDto>().ToList(),
                   UnresolvedScans = entities.OfType<UnresolvedScanDto>().ToList(),
                   Users = entities.OfType<UserDto>().ToList(),
                   Cursor = cursor,
                   DatabaseId = DatabaseId,
                   IsComplete = false,
                   TimeZone = timeZone
               };
    }

    /// <summary>
    /// Creates a command that changes the status of a volume
    /// </summary>
    /// <param name="volume">Volume the user sees</param>
    /// <param name="status">New status</param>
    /// <returns>The command</returns>
    public static SetVolumeStatusCommand CreateStatusCommand(VolumeDto volume, VolumeStatus status)
    {
        return new SetVolumeStatusCommand
               {
                   EntityId = volume.Id,
                   BaseVersion = volume.Version,
                   Status = status
               };
    }

    /// <summary>
    /// Creates the values of an item that is created together with its order
    /// </summary>
    /// <param name="volumeId">Identifier of the ordered volume</param>
    /// <param name="id">Identifier of the item, or <see langword="null"/> to generate one</param>
    /// <returns>The values</returns>
    public static CreateOrderItem CreateNewItem(Guid volumeId, Guid? id = null)
    {
        return new CreateOrderItem
               {
                   Id = id ?? Guid.CreateVersion7(),
                   VolumeId = volumeId
               };
    }

    /// <summary>
    /// Creates a command that creates an order
    /// </summary>
    /// <param name="items">Items of the order</param>
    /// <returns>The command</returns>
    public static CreateOrderCommand CreateOrderCommand(params CreateOrderItem[] items)
    {
        return new CreateOrderCommand
               {
                   EntityId = Guid.CreateVersion7(),
                   BaseVersion = 0,
                   Shop = "Shop",
                   OrderDate = new DateOnly(2026, 12, 1),
                   Items = items
               };
    }

    /// <summary>
    /// Creates a command that adds a volume to an order
    /// </summary>
    /// <param name="orderId">Identifier of the order</param>
    /// <param name="volumeId">Identifier of the volume</param>
    /// <param name="id">Identifier of the item, or <see langword="null"/> to generate one</param>
    /// <returns>The command</returns>
    public static AddOrderItemCommand CreateAddItemCommand(Guid orderId, Guid volumeId, Guid? id = null)
    {
        return new AddOrderItemCommand
               {
                   EntityId = id ?? Guid.CreateVersion7(),
                   BaseVersion = 0,
                   OrderId = orderId,
                   VolumeId = volumeId
               };
    }

    /// <summary>
    /// Creates a valid command of every type with a value in every field
    /// </summary>
    /// <returns>The commands</returns>
    public static IReadOnlyList<SyncCommand> CreateCommandsOfEveryType()
    {
        return [.. CreateCollectionCommands(), .. CreateOrderCommands(), .. CreateUnresolvedScanCommands()];
    }

    /// <summary>
    /// Creates a valid command of every type that changes a series, an edition, a single volume or its read state
    /// </summary>
    /// <returns>The commands</returns>
    private static IReadOnlyList<SyncCommand> CreateCollectionCommands()
    {
        return [
                   new CreateSeriesCommand
                   {
                       EntityId = Guid.CreateVersion7(),
                       BaseVersion = 0,
                       AniListMediaId = 30002,
                       CoverImageId = Guid.CreateVersion7(),
                       Type = SeriesType.LightNovel,
                       TitleRomaji = "Romaji",
                       TitleEnglish = "English",
                       TitleNative = "Native",
                       AniListVolumeCount = 12,
                       PublicationStatus = PublicationStatus.Hiatus
                   },
                   new UpdateSeriesCommand
                   {
                       EntityId = Guid.CreateVersion7(),
                       BaseVersion = 2,
                       Type = SeriesType.LightNovel,
                       TitleRomaji = "Romaji",
                       TitleEnglish = "English",
                       TitleNative = "Native",
                       AniListVolumeCount = 12,
                       PublicationStatus = PublicationStatus.Hiatus
                   },
                   new DeleteSeriesCommand
                   {
                       EntityId = Guid.CreateVersion7(),
                       BaseVersion = 3
                   },
                   new SetSeriesCoverCommand
                   {
                       EntityId = Guid.CreateVersion7(),
                       BaseVersion = 10,
                       CoverImageId = Guid.CreateVersion7()
                   },
                   new CreateEditionCommand
                   {
                       EntityId = Guid.CreateVersion7(),
                       BaseVersion = 0,
                       SeriesId = Guid.CreateVersion7(),
                       Name = "Edition",
                       Language = EditionLanguage.En,
                       Publisher = "Publisher",
                       IsSpecialEdition = true
                   },
                   new UpdateEditionCommand
                   {
                       EntityId = Guid.CreateVersion7(),
                       BaseVersion = 4,
                       Name = "Edition",
                       Language = EditionLanguage.En,
                       Publisher = "Publisher",
                       IsSpecialEdition = true
                   },
                   new DeleteEditionCommand
                   {
                       EntityId = Guid.CreateVersion7(),
                       BaseVersion = 5
                   },
                   new CreateVolumeCommand
                   {
                       EntityId = Guid.CreateVersion7(),
                       BaseVersion = 0,
                       EditionId = Guid.CreateVersion7(),
                       Number = 2.5m,
                       Label = "Label",
                       Isbn = Isbn,
                       ReleaseDate = new DateOnly(2026, 12, 15),
                       ListPrice = 12.99m
                   },
                   new UpdateVolumeCommand
                   {
                       EntityId = Guid.CreateVersion7(),
                       BaseVersion = 6,
                       Number = 2.5m,
                       Label = "Label",
                       Isbn = Isbn,
                       ReleaseDate = new DateOnly(2026, 12, 15),
                       ListPrice = 12.99m
                   },
                   new DeleteVolumeCommand
                   {
                       EntityId = Guid.CreateVersion7(),
                       BaseVersion = 7
                   },
                   new SetVolumeStatusCommand
                   {
                       EntityId = Guid.CreateVersion7(),
                       BaseVersion = 8,
                       Status = VolumeStatus.Received,
                       ReceivedAt = new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.FromHours(1))
                   },
                   new SetVolumeCoverCommand
                   {
                       EntityId = Guid.CreateVersion7(),
                       BaseVersion = 9,
                       CoverImageId = Guid.CreateVersion7()
                   },
                   new MarkVolumeReceivedCommand
                   {
                       EntityId = Guid.CreateVersion7(),
                       BaseVersion = 11,
                       ReceivedAt = new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.FromHours(1))
                   },
                   new SetVolumeReadOverrideCommand
                   {
                       EntityId = Guid.CreateVersion7(),
                       BaseVersion = 16,
                       UserId = Guid.CreateVersion7(),
                       VolumeId = Guid.CreateVersion7(),
                       IsRead = true
                   }
               ];
    }

    /// <summary>
    /// Creates a valid command of every type that changes an unresolved scan
    /// </summary>
    /// <returns>The commands</returns>
    private static IReadOnlyList<SyncCommand> CreateUnresolvedScanCommands()
    {
        return [
                   new CreateUnresolvedScanCommand
                   {
                       EntityId = Guid.CreateVersion7(),
                       BaseVersion = 0,
                       Isbn = Isbn,
                       ScannedAt = new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.FromHours(1))
                   },
                   new ResolveUnresolvedScanCommand
                   {
                       EntityId = Guid.CreateVersion7(),
                       BaseVersion = 17,
                       VolumeId = Guid.CreateVersion7()
                   },
                   new DismissUnresolvedScanCommand
                   {
                       EntityId = Guid.CreateVersion7(),
                       BaseVersion = 18
                   }
               ];
    }

    /// <summary>
    /// Creates a valid command of every type that changes an order or its items
    /// </summary>
    /// <returns>The commands</returns>
    private static IReadOnlyList<SyncCommand> CreateOrderCommands()
    {
        return [
                   new CreateOrderCommand
                   {
                       EntityId = Guid.CreateVersion7(),
                       BaseVersion = 0,
                       Shop = "Shop",
                       OrderDate = new DateOnly(2026, 12, 1),
                       Url = "https://example.com/orders/1",
                       OrderNumber = "A-1",
                       Items = [
                                   new CreateOrderItem
                                   {
                                       Id = Guid.CreateVersion7(),
                                       VolumeId = Guid.CreateVersion7(),
                                       Price = 12.99m,
                                       ExpectedDeliveryDate = new DateOnly(2026, 12, 15)
                                   },
                                   new CreateOrderItem
                                   {
                                       Id = Guid.CreateVersion7(),
                                       VolumeId = Guid.CreateVersion7(),
                                       Price = 7.5m,
                                       ExpectedDeliveryDate = new DateOnly(2027, 1, 15)
                                   }
                               ]
                   },
                   new UpdateOrderCommand
                   {
                       EntityId = Guid.CreateVersion7(),
                       BaseVersion = 12,
                       Shop = "Changed shop",
                       OrderDate = new DateOnly(2026, 12, 2),
                       Url = "https://example.com/orders/2",
                       OrderNumber = "A-2"
                   },
                   new AddOrderItemCommand
                   {
                       EntityId = Guid.CreateVersion7(),
                       BaseVersion = 0,
                       OrderId = Guid.CreateVersion7(),
                       VolumeId = Guid.CreateVersion7(),
                       Price = 12.99m,
                       ExpectedDeliveryDate = new DateOnly(2026, 12, 15)
                   },
                   new UpdateOrderItemCommand
                   {
                       EntityId = Guid.CreateVersion7(),
                       BaseVersion = 13,
                       Price = 9.99m,
                       ExpectedDeliveryDate = new DateOnly(2026, 12, 20)
                   },
                   new CancelOrderItemCommand
                   {
                       EntityId = Guid.CreateVersion7(),
                       BaseVersion = 14
                   },
                   new DeleteOrderCommand
                   {
                       EntityId = Guid.CreateVersion7(),
                       BaseVersion = 15
                   }
               ];
    }

    #endregion // Methods
}