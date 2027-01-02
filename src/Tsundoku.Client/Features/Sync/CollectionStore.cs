using Tsundoku.Client.Features.Covers;
using Tsundoku.Shared.Features.Account;
using Tsundoku.Shared.Features.Orders;
using Tsundoku.Shared.Features.Progress;
using Tsundoku.Shared.Features.Scan;
using Tsundoku.Shared.Features.Series;
using Tsundoku.Shared.Features.Sync;
using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Client.Features.Sync;

/// <summary>
/// Collection held in the memory of the client, which is the only source pages read from
/// </summary>
/// <remarks>
/// <para>
/// The store keeps the entities confirmed by the server and the pending commands. Pages see the confirmed entities with the
/// pending commands applied on top, so removing a pending command undoes its change. The confirmed entities are first the ones stored on the
/// device and then the ones of the server. The pending commands are the outbox: an unanswered one stays until the server has answered it.
/// </para>
/// <para>
/// Pages only use the queries, the properties except <see cref="Cursor"/> and <see cref="DatabaseId"/>, and <see cref="Changed"/>. The other
/// methods belong to the <see cref="CommandDispatcher"/> and the <see cref="SyncService"/>.
/// </para>
/// </remarks>
public sealed class CollectionStore
{
    #region Fields

    /// <summary>
    /// Pending commands in the order they were dispatched
    /// </summary>
    private readonly List<PendingCommand> _pending = [];

    /// <summary>
    /// Refusals the user has not seen yet
    /// </summary>
    private readonly List<OutboxRefusal> _refusals = [];

    /// <summary>
    /// Entities confirmed by the server
    /// </summary>
    private CollectionState _confirmed = new();

    /// <summary>
    /// Confirmed entities with the pending commands applied
    /// </summary>
    private CollectionState _view = new();

    #endregion // Fields

    #region Events

    /// <summary>
    /// Raised after the entities seen by the pages, the pending commands or the refusals may have changed or the first load has failed
    /// </summary>
    public event Action? Changed;

    #endregion // Events

    #region Properties

    /// <summary>
    /// Whether the collection has been loaded, either from the device or from the server
    /// </summary>
    public bool IsLoaded { get; private set; }

    /// <summary>
    /// Whether the collection could be loaded neither from the device nor, with the last attempt, from the server
    /// </summary>
    public bool HasLoadFailed { get; private set; }

    /// <summary>
    /// Cursor of the last changes received from the server
    /// </summary>
    public long Cursor { get; private set; }

    /// <summary>
    /// Identifier of the database the cursor belongs to, or <see langword="null"/> until the collection is loaded
    /// </summary>
    public string? DatabaseId { get; private set; }

    /// <summary>
    /// IANA identifier of the time zone configured on the server, or <see langword="null"/> until the collection is loaded
    /// </summary>
    public string? TimeZone { get; private set; }

    /// <summary>
    /// Number of changes the server has not answered yet
    /// </summary>
    public int WaitingCount => _pending.Count(pending => pending.IsAcknowledged == false);

    /// <summary>
    /// Changes that were not saved and that no page has shown, in the order in which they were refused
    /// </summary>
    public IReadOnlyList<OutboxRefusal> Refusals => _refusals;

    /// <summary>
    /// Whether all changes that wait for another attempt are stored on the device, so that closing the app does not lose them
    /// </summary>
    public bool IsOutboxStored => _pending.All(pending => pending.IsWaiting == false || pending.IsAcknowledged || pending.IsStored);

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Gets all series
    /// </summary>
    /// <returns>The series in no particular order</returns>
    public IReadOnlyList<SeriesDto> GetSeries()
    {
        return _view.Series
                    .Values
                    .Where(series => series.IsDeleted == false)
                    .ToList();
    }

    /// <summary>
    /// Finds a series
    /// </summary>
    /// <param name="id">Identifier of the series</param>
    /// <returns>The series, or <see langword="null"/> if it does not exist or is deleted</returns>
    public SeriesDto? FindSeries(Guid id)
    {
        return Find(_view.Series, id);
    }

    /// <summary>
    /// Finds the series linked to a medium on AniList
    /// </summary>
    /// <param name="aniListMediaId">Identifier of the medium on AniList</param>
    /// <returns>The series, or <see langword="null"/> if it does not exist or is deleted</returns>
    public SeriesDto? FindSeriesByAniListMediaId(int aniListMediaId)
    {
        return _view.Series
                    .Values
                    .FirstOrDefault(series => series.IsDeleted == false && series.AniListMediaId == aniListMediaId);
    }

    /// <summary>
    /// Gets the editions of all series
    /// </summary>
    /// <returns>The editions in no particular order</returns>
    public IReadOnlyList<EditionDto> GetEditions()
    {
        return _view.Editions
                    .Values
                    .Where(edition => edition.IsDeleted == false)
                    .ToList();
    }

    /// <summary>
    /// Gets the editions of a series
    /// </summary>
    /// <param name="seriesId">Identifier of the series</param>
    /// <returns>The editions ordered by their creation</returns>
    public IReadOnlyList<EditionDto> GetEditions(Guid seriesId)
    {
        return _view.Editions
                    .Values
                    .Where(edition => edition.IsDeleted == false && edition.SeriesId == seriesId)
                    .OrderBy(edition => edition.Id)
                    .ToList();
    }

    /// <summary>
    /// Finds an edition
    /// </summary>
    /// <param name="id">Identifier of the edition</param>
    /// <returns>The edition, or <see langword="null"/> if it does not exist or is deleted</returns>
    public EditionDto? FindEdition(Guid id)
    {
        return Find(_view.Editions, id);
    }

    /// <summary>
    /// Gets the volumes of all editions
    /// </summary>
    /// <returns>The volumes in no particular order</returns>
    public IReadOnlyList<VolumeDto> GetVolumes()
    {
        return _view.Volumes
                    .Values
                    .Where(volume => volume.IsDeleted == false)
                    .ToList();
    }

    /// <summary>
    /// Gets the volumes of an edition
    /// </summary>
    /// <param name="editionId">Identifier of the edition</param>
    /// <returns>The volumes ordered by their number</returns>
    public IReadOnlyList<VolumeDto> GetVolumes(Guid editionId)
    {
        return _view.Volumes
                    .Values
                    .Where(volume => volume.IsDeleted == false && volume.EditionId == editionId)
                    .OrderBy(volume => volume.Number)
                    .ThenBy(volume => volume.Id)
                    .ToList();
    }

    /// <summary>
    /// Finds a volume
    /// </summary>
    /// <param name="id">Identifier of the volume</param>
    /// <returns>The volume, or <see langword="null"/> if it does not exist or is deleted</returns>
    public VolumeDto? FindVolume(Guid id)
    {
        return Find(_view.Volumes, id);
    }

    /// <summary>
    /// Finds the volume with an ISBN
    /// </summary>
    /// <param name="isbn">13 digits of the ISBN</param>
    /// <returns>The volume, or <see langword="null"/> if no volume has the ISBN</returns>
    public VolumeDto? FindVolumeByIsbn(string isbn)
    {
        return _view.Volumes
                    .Values
                    .FirstOrDefault(volume => volume.IsDeleted == false && string.Equals(volume.Isbn, isbn, StringComparison.Ordinal));
    }

    /// <summary>
    /// Gets all orders
    /// </summary>
    /// <returns>The orders in no particular order</returns>
    public IReadOnlyList<OrderDto> GetOrders()
    {
        return _view.Orders
                    .Values
                    .Where(order => order.IsDeleted == false)
                    .ToList();
    }

    /// <summary>
    /// Finds an order
    /// </summary>
    /// <param name="id">Identifier of the order</param>
    /// <returns>The order, or <see langword="null"/> if it does not exist or is deleted</returns>
    public OrderDto? FindOrder(Guid id)
    {
        return Find(_view.Orders, id);
    }

    /// <summary>
    /// Gets the items of all orders
    /// </summary>
    /// <returns>The items in no particular order</returns>
    public IReadOnlyList<OrderItemDto> GetOrderItems()
    {
        return _view.OrderItems
                    .Values
                    .Where(item => item.IsDeleted == false)
                    .ToList();
    }

    /// <summary>
    /// Gets the items of an order
    /// </summary>
    /// <param name="orderId">Identifier of the order</param>
    /// <returns>The items ordered by their creation</returns>
    public IReadOnlyList<OrderItemDto> GetOrderItems(Guid orderId)
    {
        return _view.OrderItems
                    .Values
                    .Where(item => item.IsDeleted == false && item.OrderId == orderId)
                    .OrderBy(item => item.Id)
                    .ToList();
    }

    /// <summary>
    /// Gets the order items of a volume
    /// </summary>
    /// <param name="volumeId">Identifier of the volume</param>
    /// <returns>The items ordered by their creation</returns>
    public IReadOnlyList<OrderItemDto> GetOrderItemsOfVolume(Guid volumeId)
    {
        return _view.OrderItems
                    .Values
                    .Where(item => item.IsDeleted == false && item.VolumeId == volumeId)
                    .OrderBy(item => item.Id)
                    .ToList();
    }

    /// <summary>
    /// Gets the reading progress of all users
    /// </summary>
    /// <returns>The reading progress in no particular order</returns>
    public IReadOnlyList<ReadingProgressDto> GetReadingProgress()
    {
        return _view.ReadingProgress
                    .Values
                    .Where(progress => progress.IsDeleted == false)
                    .ToList();
    }

    /// <summary>
    /// Gets the manual read states of all users
    /// </summary>
    /// <returns>The manual read states in no particular order</returns>
    public IReadOnlyList<VolumeReadOverrideDto> GetVolumeReadOverrides()
    {
        return _view.VolumeReadOverrides
                    .Values
                    .Where(readOverride => readOverride.IsDeleted == false)
                    .ToList();
    }

    /// <summary>
    /// Gets the scans of all users that are neither resolved nor dismissed
    /// </summary>
    /// <returns>The scans in no particular order, of which several can have the same ISBN</returns>
    public IReadOnlyList<UnresolvedScanDto> GetUnresolvedScans()
    {
        return _view.UnresolvedScans
                    .Values
                    .Where(scan => scan.IsDeleted == false && scan.ResolvedVolumeId == null)
                    .ToList();
    }

    /// <summary>
    /// Gets all users
    /// </summary>
    /// <returns>The users ordered by their creation, so that every client shows them in the same order</returns>
    public IReadOnlyList<UserDto> GetUsers()
    {
        return _view.Users
                    .Values
                    .Where(user => user.IsDeleted == false)
                    .OrderBy(user => user.Id)
                    .ToList();
    }

    /// <summary>
    /// Finds a series that may be deleted, so that a refused change of it can still be named
    /// </summary>
    /// <param name="id">Identifier of the series</param>
    /// <returns>The series, or <see langword="null"/> if it is not known</returns>
    public SeriesDto? FindSeriesOrDeleted(Guid id)
    {
        return _view.Series.GetValueOrDefault(id);
    }

    /// <summary>
    /// Finds an edition that may be deleted
    /// </summary>
    /// <param name="id">Identifier of the edition</param>
    /// <returns>The edition, or <see langword="null"/> if it is not known</returns>
    public EditionDto? FindEditionOrDeleted(Guid id)
    {
        return _view.Editions.GetValueOrDefault(id);
    }

    /// <summary>
    /// Finds a volume that may be deleted
    /// </summary>
    /// <param name="id">Identifier of the volume</param>
    /// <returns>The volume, or <see langword="null"/> if it is not known</returns>
    public VolumeDto? FindVolumeOrDeleted(Guid id)
    {
        return _view.Volumes.GetValueOrDefault(id);
    }

    /// <summary>
    /// Finds an order that may be deleted
    /// </summary>
    /// <param name="id">Identifier of the order</param>
    /// <returns>The order, or <see langword="null"/> if it is not known</returns>
    public OrderDto? FindOrderOrDeleted(Guid id)
    {
        return _view.Orders.GetValueOrDefault(id);
    }

    /// <summary>
    /// Finds an order item that may be deleted
    /// </summary>
    /// <param name="id">Identifier of the order item</param>
    /// <returns>The order item, or <see langword="null"/> if it is not known</returns>
    public OrderItemDto? FindOrderItemOrDeleted(Guid id)
    {
        return _view.OrderItems.GetValueOrDefault(id);
    }

    /// <summary>
    /// Finds a scan that may be dismissed or resolved
    /// </summary>
    /// <param name="id">Identifier of the scan</param>
    /// <returns>The scan, or <see langword="null"/> if it is not known</returns>
    public UnresolvedScanDto? FindUnresolvedScanOrDeleted(Guid id)
    {
        return _view.UnresolvedScans.GetValueOrDefault(id);
    }

    /// <summary>
    /// Checks whether a change of an entity is being sent for the first time
    /// </summary>
    /// <param name="entityId">Identifier of the entity</param>
    /// <returns><see langword="true"/> if the first attempt is running</returns>
    public bool IsSending(Guid entityId)
    {
        return _pending.Exists(pending => pending.Command.EntityId == entityId && pending.IsAcknowledged == false && pending.IsWaiting == false);
    }

    /// <summary>
    /// Checks whether a change of an entity could not be sent yet and waits for another attempt
    /// </summary>
    /// <param name="entityId">Identifier of the entity</param>
    /// <returns><see langword="true"/> if a change is waiting</returns>
    public bool IsWaiting(Guid entityId)
    {
        return _pending.Exists(pending => pending.Command.EntityId == entityId && pending.IsAcknowledged == false && pending.IsWaiting);
    }

    /// <summary>
    /// Checks whether a series or volume gets another cover as soon as its image is uploaded; until then the entity has its previous cover
    /// </summary>
    /// <param name="entityId">Identifier of the series or volume</param>
    /// <returns><see langword="true"/> if the image is not uploaded yet</returns>
    public bool HasWaitingCover(Guid entityId)
    {
        return _pending.Exists(pending => pending.Command.EntityId == entityId && pending.Cover != null);
    }

    /// <summary>
    /// Adds dispatched commands, whose changes are visible at once, except for a cover, which is visible after its upload
    /// </summary>
    /// <param name="commands">Commands</param>
    /// <param name="dispatchedAt">Point in time of the dispatch</param>
    /// <param name="cover">Image the only command refers to, or <see langword="null"/> if nothing has to be uploaded</param>
    /// <param name="droppedCovers">
    /// Identifiers of the commands whose image is not uploaded yet and no longer wanted, because the new commands replace or remove the cover
    /// or delete its series or volume. They are no longer pending.
    /// </param>
    /// <returns>The pending commands in the order of the commands</returns>
    public IReadOnlyList<PendingCommand> AddPending(IReadOnlyList<SyncCommand> commands, DateTimeOffset dispatchedAt, CoverUpload? cover, out IReadOnlyList<Guid> droppedCovers)
    {
        var pending = commands.Select(command => new PendingCommand
                                                 {
                                                     Command = command,
                                                     DispatchedAt = dispatchedAt,
                                                     Cover = cover,
                                                     IsAwaited = true
                                                 })
                              .ToList();
        var previousView = _view;
        var waitingCovers = _pending.Where(entry => entry.Cover != null).ToList();

        _pending.AddRange(pending);

        BuildView();

        var dropped = waitingCovers.Where(entry => IsUnwanted(entry.Command, commands, previousView)).ToList();

        _pending.RemoveAll(dropped.Contains);

        droppedCovers = dropped.Select(entry => entry.Command.CommandId).ToList();

        Changed?.Invoke();

        return pending;
    }

    /// <summary>
    /// Takes over that the attempt to store commands on the device has ended, after which they can be sent
    /// </summary>
    /// <param name="pending">Pending commands</param>
    /// <param name="isStored">Whether the commands are stored</param>
    public void MarkSaved(IReadOnlyList<PendingCommand> pending, bool isStored)
    {
        foreach (var entry in pending)
        {
            entry.IsSaved = true;
            entry.IsStored = isStored;
        }
    }

    /// <summary>
    /// Takes over that an attempt to send commands or to upload their image was not answered
    /// </summary>
    /// <param name="pending">Pending commands</param>
    public void MarkWaiting(IReadOnlyList<PendingCommand> pending)
    {
        foreach (var entry in pending)
        {
            entry.IsWaiting = true;
        }

        Changed?.Invoke();
    }

    /// <summary>
    /// Takes over that the image of a command is uploaded: the change becomes visible and is sent after all commands that are pending now
    /// </summary>
    /// <param name="pending">Pending command</param>
    public void AcceptCover(PendingCommand pending)
    {
        pending.Cover = null;

        _pending.Remove(pending);
        _pending.Add(pending);

        UpdateView();
    }

    /// <summary>
    /// Checks whether a command is still pending
    /// </summary>
    /// <param name="pending">Command</param>
    /// <returns><see langword="false"/> if it was refused, confirmed by a pull or dropped</returns>
    public bool Contains(PendingCommand pending)
    {
        return _pending.Contains(pending);
    }

    /// <summary>
    /// Gets the commands that can be sent
    /// </summary>
    /// <returns>
    /// The unanswered commands in their order without the ones whose image is not uploaded yet, up to the first one whose attempt to be stored
    /// on the device has not ended
    /// </returns>
    public IReadOnlyList<PendingCommand> GetSendable()
    {
        return _pending.Where(pending => pending.IsAcknowledged == false && pending.Cover == null)
                       .TakeWhile(pending => pending.IsSaved)
                       .ToList();
    }

    /// <summary>
    /// Gets the commands whose image can be uploaded
    /// </summary>
    /// <returns>The commands in their order</returns>
    public IReadOnlyList<PendingCommand> GetWaitingCovers()
    {
        return _pending.Where(pending => pending.Cover != null && pending.IsSaved).ToList();
    }

    /// <summary>
    /// Processes the results of pending commands: rejected ones are undone, the others stay visible until the next pull returns their effect
    /// </summary>
    /// <param name="pending">Pending commands</param>
    /// <param name="results">Results in the order of the commands</param>
    public void Complete(IReadOnlyList<PendingCommand> pending, IReadOnlyList<SyncCommandResult> results)
    {
        foreach (var (entry, result) in pending.Zip(results))
        {
            entry.Result = result;
        }

        _pending.RemoveAll(entry => entry.Result is { Status: SyncCommandStatus.Rejected });

        UpdateView();
    }

    /// <summary>
    /// Adds refusals the user has to be told about
    /// </summary>
    /// <param name="refusals">Refusals</param>
    public void AddRefusals(IReadOnlyCollection<OutboxRefusal> refusals)
    {
        if (refusals.Count > 0)
        {
            _refusals.AddRange(refusals);

            Changed?.Invoke();
        }
    }

    /// <summary>
    /// Removes refusals
    /// </summary>
    /// <param name="refusals">Refusals; the ones that are not part of the store are ignored</param>
    public void RemoveRefusals(IReadOnlyCollection<OutboxRefusal> refusals)
    {
        if (_refusals.RemoveAll(refusals.Contains) > 0)
        {
            Changed?.Invoke();
        }
    }

    /// <summary>
    /// Adds the changes of a pull to the confirmed entities, or replaces them by a complete collection, and takes over the configured time zone
    /// </summary>
    /// <param name="changes">Changes returned by the server</param>
    /// <returns>The identifiers of the acknowledged commands, which are no longer pending</returns>
    /// <remarks>
    /// Sending and pulling never overlap, so the changes contain the effect of every acknowledged command.
    /// </remarks>
    public IReadOnlyList<Guid> ApplyChanges(SyncChangesResponse changes)
    {
        var acknowledged = _pending.Where(pending => pending.IsAcknowledged)
                                   .Select(pending => pending.Command.CommandId)
                                   .ToList();

        _pending.RemoveAll(pending => pending.IsAcknowledged);

        UpdateConfirmed(changes);
        UpdateView();

        return acknowledged;
    }

    /// <summary>
    /// Takes over everything stored on the device in one step, so that the pages never show the collection without the waiting changes
    /// </summary>
    /// <param name="collection">Stored collection, or <see langword="null"/> if there is none</param>
    /// <param name="pending">Stored commands, which are older than the ones dispatched in the meantime</param>
    /// <param name="refusals">Stored refusals</param>
    public void Restore(SyncChangesResponse? collection, IReadOnlyList<PendingCommand> pending, IReadOnlyList<OutboxRefusal> refusals)
    {
        if (collection == null && pending.Count == 0 && refusals.Count == 0)
        {
            return;
        }

        if (collection != null)
        {
            UpdateConfirmed(collection);
        }

        // A page that does not need the collection can already have dispatched a command, which is then on the device as well.
        var dispatchedIds = _pending.Select(entry => entry.Command.CommandId).ToHashSet();

        _pending.InsertRange(0, pending.Where(entry => dispatchedIds.Contains(entry.Command.CommandId) == false));
        _refusals.InsertRange(0, refusals);

        UpdateView();
    }

    /// <summary>
    /// Tells the pages that the collection could not be loaded; without effect once it is loaded, because the pages then keep showing it
    /// </summary>
    public void ReportLoadFailure()
    {
        if (IsLoaded)
        {
            return;
        }

        HasLoadFailed = true;

        Changed?.Invoke();
    }

    /// <summary>
    /// Finds an entity that is not deleted
    /// </summary>
    /// <typeparam name="TEntity">Type of the entity</typeparam>
    /// <param name="entities">Entities by their identifier</param>
    /// <param name="id">Identifier of the entity</param>
    /// <returns>The entity, or <see langword="null"/> if it does not exist or is deleted</returns>
    private static TEntity? Find<TEntity>(Dictionary<Guid, TEntity> entities, Guid id)
        where TEntity : SyncEntityDto
    {
        return entities.TryGetValue(id, out var entity) && entity.IsDeleted == false
                   ? entity
                   : null;
    }

    /// <summary>
    /// Adds or replaces entities
    /// </summary>
    /// <typeparam name="TEntity">Type of the entities</typeparam>
    /// <param name="entities">Entities by their identifier</param>
    /// <param name="changes">Changed entities</param>
    private static void Upsert<TEntity>(Dictionary<Guid, TEntity> entities, IReadOnlyList<TEntity> changes)
        where TEntity : SyncEntityDto
    {
        foreach (var entity in changes)
        {
            entities[entity.Id] = entity;
        }
    }

    /// <summary>
    /// Checks whether an image that is not uploaded yet is no longer wanted because of new commands
    /// </summary>
    /// <param name="cover">Command that assigns the image</param>
    /// <param name="commands">New commands</param>
    /// <param name="previousView">Entities before the new commands</param>
    /// <returns><see langword="true"/> if the commands set the cover of the same entity or have deleted it</returns>
    private bool IsUnwanted(SyncCommand cover, IReadOnlyList<SyncCommand> commands, CollectionState previousView)
    {
        var isReplaced = commands.Any(command => command.EntityId == cover.EntityId && command is (SetVolumeCoverCommand or SetSeriesCoverCommand));

        // An entity deleted on another device does not count: its cover is refused by the server, and the user is told about it.
        return isReplaced
               || (Find(previousView.Volumes, cover.EntityId) != null && FindVolume(cover.EntityId) == null)
               || (Find(previousView.Series, cover.EntityId) != null && FindSeries(cover.EntityId) == null);
    }

    /// <summary>
    /// Adds changes to the confirmed entities or replaces them
    /// </summary>
    /// <param name="changes">Changes returned by the server, or the collection stored on the device</param>
    private void UpdateConfirmed(SyncChangesResponse changes)
    {
        if (changes.IsComplete)
        {
            _confirmed = new CollectionState();
        }

        Upsert(_confirmed.Series, changes.Series);
        Upsert(_confirmed.Editions, changes.Editions);
        Upsert(_confirmed.Volumes, changes.Volumes);
        Upsert(_confirmed.Orders, changes.Orders);
        Upsert(_confirmed.OrderItems, changes.OrderItems);
        Upsert(_confirmed.ReadingProgress, changes.ReadingProgress);
        Upsert(_confirmed.VolumeReadOverrides, changes.VolumeReadOverrides);
        Upsert(_confirmed.UnresolvedScans, changes.UnresolvedScans);
        Upsert(_confirmed.Users, changes.Users);

        Cursor = changes.Cursor;
        DatabaseId = changes.DatabaseId;
        TimeZone = changes.TimeZone;
        IsLoaded = true;
        HasLoadFailed = false;
    }

    /// <summary>
    /// Applies the pending commands to the confirmed entities and notifies the pages
    /// </summary>
    private void UpdateView()
    {
        BuildView();

        Changed?.Invoke();
    }

    /// <summary>
    /// Applies the pending commands to the confirmed entities
    /// </summary>
    /// <remarks>
    /// A cover whose image is not uploaded yet is left out, because the browser could not load it. This also keeps the versions right: the
    /// commands dispatched in the meantime are sent before the cover.
    /// </remarks>
    private void BuildView()
    {
        var view = new CollectionState(_confirmed);

        foreach (var pending in _pending.Where(pending => pending.Cover == null))
        {
            CommandProjection.Apply(view, pending.Command, pending.DispatchedAt);
        }

        _view = view;
    }

    #endregion // Methods
}