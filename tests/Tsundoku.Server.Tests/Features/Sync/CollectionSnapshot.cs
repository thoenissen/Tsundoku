using Tsundoku.Client.Features.Sync;
using Tsundoku.Shared.Features.Orders;
using Tsundoku.Shared.Features.Progress;
using Tsundoku.Shared.Features.Scan;
using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Server.Tests.Features.Sync;

/// <summary>
/// Copy of the volumes, orders, manual read states and open unresolved scans a store shows at one point in time
/// </summary>
public sealed class CollectionSnapshot
{
    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="CollectionSnapshot"/> class
    /// </summary>
    /// <param name="store">Store to copy from</param>
    public CollectionSnapshot(CollectionStore store)
    {
        Volumes = store.GetVolumes()
                       .OrderBy(volume => volume.Id)
                       .ToList();
        Orders = store.GetOrders()
                      .OrderBy(order => order.Id)
                      .ToList();
        OrderItems = Orders.SelectMany(order => store.GetOrderItems(order.Id))
                           .ToList();
        VolumeReadOverrides = store.GetVolumeReadOverrides()
                                   .OrderBy(readOverride => readOverride.Id)
                                   .ToList();
        UnresolvedScans = store.GetUnresolvedScans()
                               .OrderBy(scan => scan.Id)
                               .ToList();
    }

    #endregion // Constructor

    #region Properties

    /// <summary>
    /// Volumes ordered by their creation
    /// </summary>
    public IReadOnlyList<VolumeDto> Volumes { get; }

    /// <summary>
    /// Orders ordered by their creation
    /// </summary>
    public IReadOnlyList<OrderDto> Orders { get; }

    /// <summary>
    /// Order items ordered by their order and their creation
    /// </summary>
    public IReadOnlyList<OrderItemDto> OrderItems { get; }

    /// <summary>
    /// Manual read states of all users ordered by their creation
    /// </summary>
    public IReadOnlyList<VolumeReadOverrideDto> VolumeReadOverrides { get; }

    /// <summary>
    /// Unresolved scans of all users ordered by their creation
    /// </summary>
    public IReadOnlyList<UnresolvedScanDto> UnresolvedScans { get; }

    #endregion // Properties
}