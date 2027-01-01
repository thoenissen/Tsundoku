using Tsundoku.Shared.Features.Account;
using Tsundoku.Shared.Features.Orders;
using Tsundoku.Shared.Features.Progress;
using Tsundoku.Shared.Features.Scan;
using Tsundoku.Shared.Features.Series;
using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Client.Features.Sync;

/// <summary>
/// Entities of the collection by their identifier, including deleted ones
/// </summary>
public sealed class CollectionState
{
    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="CollectionState"/> class without entities
    /// </summary>
    public CollectionState()
    {
        Series = [];
        Editions = [];
        Volumes = [];
        Orders = [];
        OrderItems = [];
        ReadingProgress = [];
        VolumeReadOverrides = [];
        UnresolvedScans = [];
        Users = [];
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="CollectionState"/> class with the entities of another state
    /// </summary>
    /// <param name="source">State to copy</param>
    public CollectionState(CollectionState source)
    {
        Series = new Dictionary<Guid, SeriesDto>(source.Series);
        Editions = new Dictionary<Guid, EditionDto>(source.Editions);
        Volumes = new Dictionary<Guid, VolumeDto>(source.Volumes);
        Orders = new Dictionary<Guid, OrderDto>(source.Orders);
        OrderItems = new Dictionary<Guid, OrderItemDto>(source.OrderItems);
        ReadingProgress = new Dictionary<Guid, ReadingProgressDto>(source.ReadingProgress);
        VolumeReadOverrides = new Dictionary<Guid, VolumeReadOverrideDto>(source.VolumeReadOverrides);
        UnresolvedScans = new Dictionary<Guid, UnresolvedScanDto>(source.UnresolvedScans);
        Users = new Dictionary<Guid, UserDto>(source.Users);
    }

    #endregion // Constructor

    #region Properties

    /// <summary>
    /// Series
    /// </summary>
    public Dictionary<Guid, SeriesDto> Series { get; }

    /// <summary>
    /// Editions
    /// </summary>
    public Dictionary<Guid, EditionDto> Editions { get; }

    /// <summary>
    /// Volumes
    /// </summary>
    public Dictionary<Guid, VolumeDto> Volumes { get; }

    /// <summary>
    /// Orders
    /// </summary>
    public Dictionary<Guid, OrderDto> Orders { get; }

    /// <summary>
    /// Order items
    /// </summary>
    public Dictionary<Guid, OrderItemDto> OrderItems { get; }

    /// <summary>
    /// Reading progress of all users
    /// </summary>
    public Dictionary<Guid, ReadingProgressDto> ReadingProgress { get; }

    /// <summary>
    /// Manual read states of all users
    /// </summary>
    public Dictionary<Guid, VolumeReadOverrideDto> VolumeReadOverrides { get; }

    /// <summary>
    /// Unresolved scans of all users, including resolved ones
    /// </summary>
    public Dictionary<Guid, UnresolvedScanDto> UnresolvedScans { get; }

    /// <summary>
    /// Users
    /// </summary>
    public Dictionary<Guid, UserDto> Users { get; }

    #endregion // Properties
}