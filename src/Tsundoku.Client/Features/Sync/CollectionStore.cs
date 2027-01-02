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
/// device and then the ones of the server.
/// </para>
/// <para>
/// Pages only use the queries, <see cref="IsLoaded"/>, <see cref="HasLoadFailed"/> and <see cref="Changed"/>, and <see cref="CollectionCalendar"/> uses <see cref="TimeZone"/>. The other methods belong to the <see cref="CommandDispatcher"/> and the <see cref="SyncService"/>.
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
    /// Raised after the entities seen by the pages may have changed or the first load has failed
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
    /// Adds dispatched commands, whose changes are visible at once
    /// </summary>
    /// <param name="commands">Commands</param>
    /// <param name="dispatchedAt">Point in time of the dispatch</param>
    /// <returns>The pending commands in the order of the commands</returns>
    public IReadOnlyList<PendingCommand> AddPending(IReadOnlyList<SyncCommand> commands, DateTimeOffset dispatchedAt)
    {
        var pending = commands.Select(command => new PendingCommand
                                                 {
                                                     Command = command,
                                                     DispatchedAt = dispatchedAt
                                                 })
                              .ToList();

        _pending.AddRange(pending);

        UpdateView();

        return pending;
    }

    /// <summary>
    /// Processes the results of pending commands: rejected ones are undone, the others stay visible until the next pull returns their effect
    /// </summary>
    /// <param name="pending">Pending commands</param>
    /// <param name="results">Results in the order of the commands</param>
    public void Complete(IReadOnlyList<PendingCommand> pending, IReadOnlyList<SyncCommandResult> results)
    {
        var rejected = new List<PendingCommand>();

        foreach (var (command, result) in pending.Zip(results))
        {
            if (result.Status == SyncCommandStatus.Rejected)
            {
                rejected.Add(command);
            }
            else
            {
                command.IsAcknowledged = true;
            }
        }

        Discard(rejected);
    }

    /// <summary>
    /// Removes pending commands, which undoes their changes
    /// </summary>
    /// <param name="pending">Pending commands</param>
    public void Discard(IReadOnlyCollection<PendingCommand> pending)
    {
        if (RemovePending(pending) > 0)
        {
            UpdateView();
        }
    }

    /// <summary>
    /// Adds the changes of a pull to the confirmed entities, or replaces them by a complete collection, and takes over the configured time zone
    /// </summary>
    /// <param name="changes">Changes returned by the server, or the collection stored on the device</param>
    /// <param name="abandoned">Pending commands without a result, which are removed in the same step</param>
    /// <remarks>
    /// Sending and pulling never overlap, so the changes contain the effect of every acknowledged command. These commands are removed as well.
    /// </remarks>
    public void ApplyChanges(SyncChangesResponse changes, IReadOnlyCollection<PendingCommand> abandoned)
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

        _pending.RemoveAll(pending => pending.IsAcknowledged);

        RemovePending(abandoned);

        Cursor = changes.Cursor;
        DatabaseId = changes.DatabaseId;
        TimeZone = changes.TimeZone;
        IsLoaded = true;
        HasLoadFailed = false;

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
    /// Removes pending commands without updating the view
    /// </summary>
    /// <param name="pending">Pending commands</param>
    /// <returns>The number of removed commands</returns>
    private int RemovePending(IReadOnlyCollection<PendingCommand> pending)
    {
        return _pending.RemoveAll(pending.Contains);
    }

    /// <summary>
    /// Applies the pending commands to the confirmed entities and notifies the pages
    /// </summary>
    private void UpdateView()
    {
        var view = new CollectionState(_confirmed);

        foreach (var pending in _pending)
        {
            CommandProjection.Apply(view, pending.Command, pending.DispatchedAt);
        }

        _view = view;

        Changed?.Invoke();
    }

    #endregion // Methods
}