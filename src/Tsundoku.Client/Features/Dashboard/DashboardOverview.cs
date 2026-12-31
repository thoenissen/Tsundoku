using Tsundoku.Client.Features.Sync;
using Tsundoku.Shared.Features.Orders;
using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Client.Features.Dashboard;

/// <summary>
/// Selects the entries of the dashboard
/// </summary>
public static class DashboardOverview
{
    #region Constants

    /// <summary>
    /// Number of days of a week
    /// </summary>
    private const int DaysPerWeek = 7;

    #endregion // Constants

    #region Methods

    /// <summary>
    /// Gets the ordered volumes that are released in the current week
    /// </summary>
    /// <param name="store">Store holding the collection</param>
    /// <param name="today">Current date of the collection</param>
    /// <returns>The volumes, starting with the earliest release</returns>
    /// <remarks>
    /// The week starts on Monday in every language, so that all users see the same volumes.
    /// </remarks>
    public static IReadOnlyList<VolumeDto> GetReleases(CollectionStore store, DateOnly today)
    {
        var daysSinceMonday = ((int)today.DayOfWeek - (int)DayOfWeek.Monday + DaysPerWeek) % DaysPerWeek;
        var monday = today.AddDays(-daysSinceMonday);
        var sunday = monday.AddDays(DaysPerWeek - 1);

        return store.GetVolumes()
                    .Where(volume => volume.Status == VolumeStatus.Ordered
                                     && volume.ReleaseDate >= monday
                                     && volume.ReleaseDate <= sunday)
                    .OrderBy(volume => volume.ReleaseDate)
                    .ThenBy(volume => GetSeriesTitle(store, volume), StringComparer.CurrentCultureIgnoreCase)
                    .ThenBy(volume => volume.Number)
                    .ThenBy(volume => volume.Id)
                    .ToList();
    }

    /// <summary>
    /// Gets the deliveries whose expected date has passed
    /// </summary>
    /// <param name="store">Store holding the collection</param>
    /// <param name="today">Current date of the collection</param>
    /// <returns>The open order items with their order and their volume, starting with the longest overdue one</returns>
    /// <remarks>
    /// A volume that was ordered several times is listed once per overdue item, but not at all once it is received.
    /// </remarks>
    public static IReadOnlyList<(OrderItemDto Item, OrderDto Order, VolumeDto Volume)> GetOverdueDeliveries(CollectionStore store, DateOnly today)
    {
        var deliveries = new List<(OrderItemDto Item, OrderDto Order, VolumeDto Volume)>();

        foreach (var item in store.GetOrderItems())
        {
            if (OrderItemRules.IsOpen(item.IsCancelled, item.DeliveredAt)
                && item.ExpectedDeliveryDate < today
                && store.FindOrder(item.OrderId) is { } order
                && store.FindVolume(item.VolumeId) is { } volume
                && volume.Status != VolumeStatus.Received)
            {
                deliveries.Add((item, order, volume));
            }
        }

        return deliveries.OrderBy(delivery => delivery.Item.ExpectedDeliveryDate)
                         .ThenBy(delivery => GetSeriesTitle(store, delivery.Volume), StringComparer.CurrentCultureIgnoreCase)
                         .ThenBy(delivery => delivery.Volume.Number)
                         .ThenBy(delivery => delivery.Item.Id)
                         .ToList();
    }

    /// <summary>
    /// Gets the title of the series a volume belongs to
    /// </summary>
    /// <param name="store">Store holding the collection</param>
    /// <param name="volume">Volume</param>
    /// <returns>The title, or <see langword="null"/> if the series does not exist</returns>
    private static string? GetSeriesTitle(CollectionStore store, VolumeDto volume)
    {
        return store.FindEdition(volume.EditionId) is { } edition
                   ? store.FindSeries(edition.SeriesId)?.TitleRomaji
                   : null;
    }

    #endregion // Methods
}