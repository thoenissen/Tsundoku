using Tsundoku.Shared.Features.Orders;
using Tsundoku.Shared.Features.Progress;
using Tsundoku.Shared.Features.Scan;
using Tsundoku.Shared.Features.Series;
using Tsundoku.Shared.Features.Sync;
using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Client.Features.Sync;

/// <summary>
/// Applies commands to the entities of the client the way the server applies them
/// </summary>
/// <remarks>
/// A command the server would reject because of the state of the collection has no effect. The version of an entity only changes
/// when the entity does, so a second command issued before the first one is answered carries the right version.
/// </remarks>
public static class CommandProjection
{
    #region Methods

    /// <summary>
    /// Applies a command
    /// </summary>
    /// <param name="state">Entities to change</param>
    /// <param name="command">Command</param>
    /// <param name="dispatchedAt">Point in time at which the command was dispatched</param>
    public static void Apply(CollectionState state, SyncCommand command, DateTimeOffset dispatchedAt)
    {
        switch (command)
        {
            case CreateSeriesCommand create:
                {
                    CreateSeries(state, create);
                }
                break;

            case UpdateSeriesCommand update:
                {
                    Change(state.Series, update.EntityId, series => Update(series, update));
                }
                break;

            case DeleteSeriesCommand delete:
                {
                    DeleteSeries(state, delete.EntityId);
                }
                break;

            case SetSeriesCoverCommand cover:
                {
                    // The client cannot check whether the image is stored. If it is not, the server rejects the command, which undoes the change.
                    Change(state.Series,
                           cover.EntityId,
                           series => series with
                                            {
                                                CoverImageId = cover.CoverImageId
                                            });
                }
                break;

            case CreateEditionCommand create:
                {
                    CreateEdition(state, create);
                }
                break;

            case UpdateEditionCommand update:
                {
                    Change(state.Editions, update.EntityId, edition => Update(edition, update));
                }
                break;

            case DeleteEditionCommand delete:
                {
                    DeleteEdition(state, delete.EntityId);
                }
                break;

            default:
                {
                    ApplyToVolume(state, command, dispatchedAt);
                }
                break;
        }
    }

    /// <summary>
    /// Applies a command of a volume or its manual read state
    /// </summary>
    /// <param name="state">Entities to change</param>
    /// <param name="command">Command</param>
    /// <param name="dispatchedAt">Point in time at which the command was dispatched</param>
    private static void ApplyToVolume(CollectionState state, SyncCommand command, DateTimeOffset dispatchedAt)
    {
        switch (command)
        {
            case CreateVolumeCommand create:
                {
                    CreateVolume(state, create);
                }
                break;

            case UpdateVolumeCommand update:
                {
                    if (IsIsbnUsedByOtherVolume(state, update) == false)
                    {
                        Change(state.Volumes, update.EntityId, volume => Update(volume, update));
                    }
                }
                break;

            case DeleteVolumeCommand delete:
                {
                    DeleteVolume(state, delete.EntityId);
                }
                break;

            case SetVolumeStatusCommand status:
                {
                    SetStatus(state, status.EntityId, status.Status, status.ReceivedAt ?? dispatchedAt);
                }
                break;

            case MarkVolumeReceivedCommand received:
                {
                    SetStatus(state, received.EntityId, VolumeStatus.Received, received.ReceivedAt ?? dispatchedAt);
                }
                break;

            case SetVolumeCoverCommand cover:
                {
                    // The client cannot check whether the image is stored. If it is not, the server rejects the command, which undoes the change.
                    Change(state.Volumes,
                           cover.EntityId,
                           volume => volume with
                                            {
                                                CoverImageId = cover.CoverImageId
                                            });
                }
                break;

            case SetVolumeReadOverrideCommand readOverride:
                {
                    SetReadOverride(state, readOverride);
                }
                break;

            default:
                {
                    ApplyToOrder(state, command);
                }
                break;
        }
    }

    /// <summary>
    /// Applies a command of an order or an order item
    /// </summary>
    /// <param name="state">Entities to change</param>
    /// <param name="command">Command</param>
    private static void ApplyToOrder(CollectionState state, SyncCommand command)
    {
        switch (command)
        {
            case CreateOrderCommand create:
                {
                    CreateOrder(state, create);
                }
                break;

            case UpdateOrderCommand update:
                {
                    Change(state.Orders, update.EntityId, order => Update(order, update));
                }
                break;

            case DeleteOrderCommand delete:
                {
                    DeleteOrder(state, delete.EntityId);
                }
                break;

            case AddOrderItemCommand add:
                {
                    AddOrderItem(state, add);
                }
                break;

            case UpdateOrderItemCommand update:
                {
                    Change(state.OrderItems,
                           update.EntityId,
                           item => item with
                                        {
                                            Price = update.Price,
                                            ExpectedDeliveryDate = update.ExpectedDeliveryDate
                                        });
                }
                break;

            case CancelOrderItemCommand cancel:
                {
                    CancelOrderItem(state, cancel.EntityId);
                }
                break;

            default:
                {
                    ApplyToUnresolvedScan(state, command);
                }
                break;
        }
    }

    /// <summary>
    /// Applies a command of an unresolved scan
    /// </summary>
    /// <param name="state">Entities to change</param>
    /// <param name="command">Command</param>
    private static void ApplyToUnresolvedScan(CollectionState state, SyncCommand command)
    {
        switch (command)
        {
            case CreateUnresolvedScanCommand create:
                {
                    state.UnresolvedScans.TryAdd(create.EntityId,
                                                 new UnresolvedScanDto
                                                 {
                                                     Id = create.EntityId,
                                                     Version = 1,
                                                     Isbn = create.Isbn,
                                                     ScannedAt = create.ScannedAt
                                                 });
                }
                break;

            case ResolveUnresolvedScanCommand resolve:
                {
                    ResolveUnresolvedScan(state, resolve);
                }
                break;

            case DismissUnresolvedScanCommand dismiss:
                {
                    Delete(state.UnresolvedScans, dismiss.EntityId);
                }
                break;

            default:
                {
                    throw new NotSupportedException($"The command type '{command.GetType().Name}' is not supported.");
                }
        }
    }

    /// <summary>
    /// Resolves a scan unless the scan or the volume is missing or the volume does not have the ISBN of the scan
    /// </summary>
    /// <param name="state">Entities to change</param>
    /// <param name="command">Command</param>
    private static void ResolveUnresolvedScan(CollectionState state, ResolveUnresolvedScanCommand command)
    {
        if (IsAvailable(state.Volumes, command.VolumeId) == false)
        {
            return;
        }

        var volumeIsbn = state.Volumes[command.VolumeId].Isbn;

        Change(state.UnresolvedScans,
               command.EntityId,
               scan => scan.Isbn == volumeIsbn
                           ? scan with
                                  {
                                      ResolvedVolumeId = command.VolumeId
                                  }
                           : scan);
    }

    /// <summary>
    /// Creates a series unless it already exists or another series is linked to the same medium on AniList
    /// </summary>
    /// <param name="state">Entities to change</param>
    /// <param name="command">Command</param>
    /// <remarks>
    /// The client cannot check whether the cover is stored. If it is not, the server rejects the command, which undoes the series.
    /// </remarks>
    private static void CreateSeries(CollectionState state, CreateSeriesCommand command)
    {
        if (state.Series.Values.Any(series => series.IsDeleted == false && series.AniListMediaId == command.AniListMediaId))
        {
            return;
        }

        state.Series.TryAdd(command.EntityId,
                            new SeriesDto
                            {
                                Id = command.EntityId,
                                Version = 1,
                                AniListMediaId = command.AniListMediaId,
                                Type = command.Type,
                                TitleRomaji = command.TitleRomaji,
                                TitleEnglish = command.TitleEnglish,
                                TitleNative = command.TitleNative,
                                CoverImageId = command.CoverImageId,
                                AniListVolumeCount = command.AniListVolumeCount,
                                PublicationStatus = command.PublicationStatus
                            });
    }

    /// <summary>
    /// Creates an edition unless it already exists or its series is missing
    /// </summary>
    /// <param name="state">Entities to change</param>
    /// <param name="command">Command</param>
    private static void CreateEdition(CollectionState state, CreateEditionCommand command)
    {
        if (IsAvailable(state.Series, command.SeriesId) == false)
        {
            return;
        }

        state.Editions.TryAdd(command.EntityId,
                              new EditionDto
                              {
                                  Id = command.EntityId,
                                  Version = 1,
                                  SeriesId = command.SeriesId,
                                  Name = command.Name,
                                  Language = command.Language,
                                  Publisher = command.Publisher,
                                  IsSpecialEdition = command.IsSpecialEdition
                              });
    }

    /// <summary>
    /// Creates a volume unless it already exists, its edition is missing or its ISBN is already used
    /// </summary>
    /// <param name="state">Entities to change</param>
    /// <param name="command">Command</param>
    private static void CreateVolume(CollectionState state, CreateVolumeCommand command)
    {
        if (IsAvailable(state.Editions, command.EditionId) == false
            || IsIsbnUsedByOtherVolume(state, command))
        {
            return;
        }

        state.Volumes.TryAdd(command.EntityId,
                             new VolumeDto
                             {
                                 Id = command.EntityId,
                                 Version = 1,
                                 EditionId = command.EditionId,
                                 Number = command.Number,
                                 Label = command.Label,
                                 Isbn = command.Isbn,
                                 ReleaseDate = command.ReleaseDate,
                                 ListPrice = command.ListPrice,
                                 Status = VolumeStatus.NotOwned
                             });
    }

    /// <summary>
    /// Creates an order with its items, unless one of them already exists or one of the volumes cannot be ordered
    /// </summary>
    /// <param name="state">Entities to change</param>
    /// <param name="command">Command</param>
    private static void CreateOrder(CollectionState state, CreateOrderCommand command)
    {
        if (state.Orders.ContainsKey(command.EntityId)
            || command.Items.Any(item => state.OrderItems.ContainsKey(item.Id) || CanBeOrdered(state, item.VolumeId) == false))
        {
            return;
        }

        state.Orders.Add(command.EntityId,
                         new OrderDto
                         {
                             Id = command.EntityId,
                             Version = 1,
                             Shop = command.Shop,
                             OrderDate = command.OrderDate,
                             Url = command.Url,
                             OrderNumber = command.OrderNumber
                         });

        foreach (var item in command.Items)
        {
            AddOrderItem(state,
                         new OrderItemDto
                         {
                             Id = item.Id,
                             Version = 1,
                             OrderId = command.EntityId,
                             VolumeId = item.VolumeId,
                             Price = item.Price,
                             ExpectedDeliveryDate = item.ExpectedDeliveryDate
                         });
        }
    }

    /// <summary>
    /// Adds a volume to an order, unless the item already exists, the order is missing or the volume cannot be ordered
    /// </summary>
    /// <param name="state">Entities to change</param>
    /// <param name="command">Command</param>
    private static void AddOrderItem(CollectionState state, AddOrderItemCommand command)
    {
        if (state.OrderItems.ContainsKey(command.EntityId)
            || IsAvailable(state.Orders, command.OrderId) == false
            || CanBeOrdered(state, command.VolumeId) == false)
        {
            return;
        }

        AddOrderItem(state,
                     new OrderItemDto
                     {
                         Id = command.EntityId,
                         Version = 1,
                         OrderId = command.OrderId,
                         VolumeId = command.VolumeId,
                         Price = command.Price,
                         ExpectedDeliveryDate = command.ExpectedDeliveryDate
                     });
    }

    /// <summary>
    /// Adds an item and sets its volume to ordered
    /// </summary>
    /// <param name="state">Entities to change</param>
    /// <param name="item">Item</param>
    private static void AddOrderItem(CollectionState state, OrderItemDto item)
    {
        state.OrderItems.Add(item.Id, item);

        Change(state.Volumes,
               item.VolumeId,
               volume => volume with
                                {
                                    Status = VolumeStatus.Ordered
                                });
    }

    /// <summary>
    /// Cancels an open order item and resets its volume according to the shared rule
    /// </summary>
    /// <param name="state">Entities to change</param>
    /// <param name="id">Identifier of the item</param>
    private static void CancelOrderItem(CollectionState state, Guid id)
    {
        if (IsAvailable(state.OrderItems, id) == false
            || IsOpen(state.OrderItems[id]) == false)
        {
            return;
        }

        Change(state.OrderItems,
               id,
               item => item with
                            {
                                IsCancelled = true
                            });

        ResetVolumeWithoutOpenItem(state, state.OrderItems[id].VolumeId);
    }

    /// <summary>
    /// Resets a volume according to the shared rule after an open item of it was cancelled or deleted
    /// </summary>
    /// <param name="state">Entities to change, in which the item is no longer open</param>
    /// <param name="volumeId">Identifier of the volume</param>
    private static void ResetVolumeWithoutOpenItem(CollectionState state, Guid volumeId)
    {
        var hasOtherOpenItem = GetOrderItems(state, volumeId).Any(IsOpen);

        Change(state.Volumes,
               volumeId,
               volume => volume with
                                {
                                    Status = OrderItemRules.GetStatusAfterCancellation(volume.Status, hasOtherOpenItem)
                                });
    }

    /// <summary>
    /// Replaces the editable values of a series except its cover
    /// </summary>
    /// <param name="series">Series</param>
    /// <param name="command">Command</param>
    /// <returns>The changed series</returns>
    private static SeriesDto Update(SeriesDto series, UpdateSeriesCommand command)
    {
        return series with
                      {
                          Type = command.Type,
                          TitleRomaji = command.TitleRomaji,
                          TitleEnglish = command.TitleEnglish,
                          TitleNative = command.TitleNative,
                          AniListVolumeCount = command.AniListVolumeCount,
                          PublicationStatus = command.PublicationStatus
                      };
    }

    /// <summary>
    /// Replaces the editable values of an edition
    /// </summary>
    /// <param name="edition">Edition</param>
    /// <param name="command">Command</param>
    /// <returns>The changed edition</returns>
    private static EditionDto Update(EditionDto edition, UpdateEditionCommand command)
    {
        return edition with
                       {
                           Name = command.Name,
                           Language = command.Language,
                           Publisher = command.Publisher,
                           IsSpecialEdition = command.IsSpecialEdition
                       };
    }

    /// <summary>
    /// Replaces the editable values of a volume except its status
    /// </summary>
    /// <param name="volume">Volume</param>
    /// <param name="command">Command</param>
    /// <returns>The changed volume</returns>
    private static VolumeDto Update(VolumeDto volume, UpdateVolumeCommand command)
    {
        return volume with
                      {
                          Number = command.Number,
                          Label = command.Label,
                          Isbn = command.Isbn,
                          ReleaseDate = command.ReleaseDate,
                          ListPrice = command.ListPrice
                      };
    }

    /// <summary>
    /// Replaces the editable values of an order
    /// </summary>
    /// <param name="order">Order</param>
    /// <param name="command">Command</param>
    /// <returns>The changed order</returns>
    private static OrderDto Update(OrderDto order, UpdateOrderCommand command)
    {
        return order with
                     {
                         Shop = command.Shop,
                         OrderDate = command.OrderDate,
                         Url = command.Url,
                         OrderNumber = command.OrderNumber
                     };
    }

    /// <summary>
    /// Changes the status of a volume. A receipt delivers the open item that was added first, and changing the volume back to ordered
    /// reopens this item
    /// </summary>
    /// <param name="state">Entities to change</param>
    /// <param name="id">Identifier of the volume</param>
    /// <param name="status">New status</param>
    /// <param name="dispatchedAt">Point in time at which the command was dispatched</param>
    private static void SetStatus(CollectionState state, Guid id, VolumeStatus status, DateTimeOffset dispatchedAt)
    {
        if (IsAvailable(state.Volumes, id) == false)
        {
            return;
        }

        var before = state.Volumes[id];

        if (before.Status != VolumeStatus.Received && status == VolumeStatus.Received)
        {
            SetDeliveredAt(state, GetOrderItems(state, id).FirstOrDefault(IsOpen), dispatchedAt);
        }
        else if (before.Status == VolumeStatus.Received && status == VolumeStatus.Ordered && before.ReceivedAt != null)
        {
            SetDeliveredAt(state, GetOrderItems(state, id).FirstOrDefault(item => item.DeliveredAt == before.ReceivedAt), null);
        }

        Change(state.Volumes,
               id,
               volume => volume with
                                {
                                    Status = status,
                                    ReceivedAt = VolumeReceipt.GetReceivedAt(volume.Status, volume.ReceivedAt, status, dispatchedAt)
                                });
    }

    /// <summary>
    /// Delivers or reopens an order item
    /// </summary>
    /// <param name="state">Entities to change</param>
    /// <param name="item">Item, or <see langword="null"/> to change nothing</param>
    /// <param name="deliveredAt">Point in time of the delivery, or <see langword="null"/> to reopen the item</param>
    private static void SetDeliveredAt(CollectionState state, OrderItemDto? item, DateTimeOffset? deliveredAt)
    {
        if (item == null)
        {
            return;
        }

        Change(state.OrderItems,
               item.Id,
               current => current with
                                  {
                                      DeliveredAt = deliveredAt
                                  });
    }

    /// <summary>
    /// Sets, changes or removes the manual read state of a user for a volume, unless the volume is missing or the identifier of a new one is already used
    /// </summary>
    /// <param name="state">Entities to change</param>
    /// <param name="command">Command</param>
    /// <remarks>
    /// The client cannot check whether the user is the signed-in one. If not, the server rejects the command, which undoes the change.
    /// </remarks>
    private static void SetReadOverride(CollectionState state, SetVolumeReadOverrideCommand command)
    {
        if (IsAvailable(state.Volumes, command.VolumeId) == false)
        {
            return;
        }

        var current = GetReadOverrides(state, command.VolumeId).Find(readOverride => readOverride.UserId == command.UserId);

        if (command.IsRead is not { } isRead)
        {
            if (current != null)
            {
                Delete(state.VolumeReadOverrides, current.Id);
            }
        }
        else if (current != null)
        {
            Change(state.VolumeReadOverrides,
                   current.Id,
                   readOverride => readOverride with
                                                {
                                                    IsRead = isRead
                                                });
        }
        else
        {
            state.VolumeReadOverrides.TryAdd(command.EntityId,
                                             new VolumeReadOverrideDto
                                             {
                                                 Id = command.EntityId,
                                                 Version = 1,
                                                 UserId = command.UserId,
                                                 VolumeId = command.VolumeId,
                                                 IsRead = isRead
                                             });
        }
    }

    /// <summary>
    /// Gets the manual read states of a volume that are not deleted
    /// </summary>
    /// <param name="state">Entities of the collection</param>
    /// <param name="volumeId">Identifier of the volume</param>
    /// <returns>The manual read states of all users</returns>
    private static List<VolumeReadOverrideDto> GetReadOverrides(CollectionState state, Guid volumeId)
    {
        return state.VolumeReadOverrides
                    .Values
                    .Where(readOverride => readOverride.IsDeleted == false && readOverride.VolumeId == volumeId)
                    .ToList();
    }

    /// <summary>
    /// Gets the order items of a volume that are not deleted
    /// </summary>
    /// <param name="state">Entities of the collection</param>
    /// <param name="volumeId">Identifier of the volume</param>
    /// <returns>The items ordered by their creation</returns>
    private static List<OrderItemDto> GetOrderItems(CollectionState state, Guid volumeId)
    {
        return state.OrderItems
                    .Values
                    .Where(item => item.IsDeleted == false && item.VolumeId == volumeId)
                    .OrderBy(item => item.Id)
                    .ToList();
    }

    /// <summary>
    /// Checks whether the delivery of an order item is outstanding
    /// </summary>
    /// <param name="item">Item</param>
    /// <returns><see langword="true"/> if the item is open</returns>
    private static bool IsOpen(OrderItemDto item)
    {
        return OrderItemRules.IsOpen(item.IsCancelled, item.DeliveredAt);
    }

    /// <summary>
    /// Checks whether a volume is available and not received yet
    /// </summary>
    /// <param name="state">Entities of the collection</param>
    /// <param name="volumeId">Identifier of the volume</param>
    /// <returns><see langword="true"/> if the volume can be ordered</returns>
    private static bool CanBeOrdered(CollectionState state, Guid volumeId)
    {
        return IsAvailable(state.Volumes, volumeId)
               && OrderItemRules.CanBeOrdered(state.Volumes[volumeId].Status);
    }

    /// <summary>
    /// Deletes a series with its editions, volumes, their order items and their manual read states
    /// </summary>
    /// <param name="state">Entities to change</param>
    /// <param name="id">Identifier of the series</param>
    private static void DeleteSeries(CollectionState state, Guid id)
    {
        if (IsAvailable(state.Series, id) == false)
        {
            return;
        }

        var editionIds = state.Editions
                              .Values
                              .Where(edition => edition.SeriesId == id)
                              .Select(edition => edition.Id)
                              .ToList();

        foreach (var editionId in editionIds)
        {
            DeleteEdition(state, editionId);
        }

        Delete(state.Series, id);
    }

    /// <summary>
    /// Deletes an edition with its volumes, their order items and their manual read states
    /// </summary>
    /// <param name="state">Entities to change</param>
    /// <param name="id">Identifier of the edition</param>
    private static void DeleteEdition(CollectionState state, Guid id)
    {
        if (IsAvailable(state.Editions, id) == false)
        {
            return;
        }

        var volumeIds = state.Volumes
                             .Values
                             .Where(volume => volume.EditionId == id)
                             .Select(volume => volume.Id)
                             .ToList();

        foreach (var volumeId in volumeIds)
        {
            DeleteVolume(state, volumeId);
        }

        Delete(state.Editions, id);
    }

    /// <summary>
    /// Deletes a volume with its order items and its manual read states; the orders stay
    /// </summary>
    /// <param name="state">Entities to change</param>
    /// <param name="id">Identifier of the volume</param>
    private static void DeleteVolume(CollectionState state, Guid id)
    {
        foreach (var item in GetOrderItems(state, id))
        {
            Delete(state.OrderItems, item.Id);
        }

        foreach (var readOverride in GetReadOverrides(state, id))
        {
            Delete(state.VolumeReadOverrides, readOverride.Id);
        }

        Delete(state.Volumes, id);
    }

    /// <summary>
    /// Deletes an order with its items in every state and resets the volumes of the open ones according to the shared rule
    /// </summary>
    /// <param name="state">Entities to change</param>
    /// <param name="id">Identifier of the order</param>
    private static void DeleteOrder(CollectionState state, Guid id)
    {
        if (IsAvailable(state.Orders, id) == false)
        {
            return;
        }

        var items = state.OrderItems
                         .Values
                         .Where(item => item.IsDeleted == false && item.OrderId == id)
                         .ToList();

        foreach (var item in items)
        {
            Delete(state.OrderItems, item.Id);
        }

        // All items are deleted before, so that several open items of the same volume do not keep it ordered.
        foreach (var volumeId in items.Where(IsOpen).Select(item => item.VolumeId).Distinct())
        {
            ResetVolumeWithoutOpenItem(state, volumeId);
        }

        Delete(state.Orders, id);
    }

    /// <summary>
    /// Deletes a single entity
    /// </summary>
    /// <typeparam name="TEntity">Type of the entity</typeparam>
    /// <param name="entities">Entities by their identifier</param>
    /// <param name="id">Identifier of the entity</param>
    private static void Delete<TEntity>(Dictionary<Guid, TEntity> entities, Guid id)
        where TEntity : SyncEntityDto
    {
        Change(entities,
               id,
               entity => entity with
                                {
                                    IsDeleted = true
                                });
    }

    /// <summary>
    /// Replaces an entity and raises its version, unless it is missing, deleted or keeps its values
    /// </summary>
    /// <typeparam name="TEntity">Type of the entity</typeparam>
    /// <param name="entities">Entities by their identifier</param>
    /// <param name="id">Identifier of the entity</param>
    /// <param name="change">Creates the changed entity</param>
    private static void Change<TEntity>(Dictionary<Guid, TEntity> entities, Guid id, Func<TEntity, SyncEntityDto> change)
        where TEntity : SyncEntityDto
    {
        if (entities.TryGetValue(id, out var current) == false || current.IsDeleted)
        {
            return;
        }

        var changed = change(current);

        if (changed.Equals(current))
        {
            return;
        }

        // The copy of a record has the type of the original, although it is declared with the base type.
        entities[id] = (TEntity)(changed with
                                         {
                                             Version = current.Version + 1
                                         });
    }

    /// <summary>
    /// Checks whether an entity exists and is not deleted
    /// </summary>
    /// <typeparam name="TEntity">Type of the entity</typeparam>
    /// <param name="entities">Entities by their identifier</param>
    /// <param name="id">Identifier of the entity</param>
    /// <returns><see langword="true"/> if the entity is available</returns>
    private static bool IsAvailable<TEntity>(Dictionary<Guid, TEntity> entities, Guid id)
        where TEntity : SyncEntityDto
    {
        return entities.TryGetValue(id, out var entity)
               && entity.IsDeleted == false;
    }

    /// <summary>
    /// Checks whether another volume that is not deleted has the ISBN of a command
    /// </summary>
    /// <param name="state">Entities of the collection</param>
    /// <param name="command">Command carrying the ISBN</param>
    /// <returns><see langword="true"/> if the ISBN is already used</returns>
    private static bool IsIsbnUsedByOtherVolume(CollectionState state, VolumeDataCommand command)
    {
        return command.Isbn != null
               && state.Volumes.Values.Any(volume => volume.IsDeleted == false && volume.Isbn == command.Isbn && volume.Id != command.EntityId);
    }

    #endregion // Methods
}