using Tsundoku.Shared.Features.Orders;
using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Client.Tests.Features.Orders;

/// <summary>
/// Tests the rules that connect order items with the status of their volumes
/// </summary>
public sealed class OrderItemRulesTests
{
    #region Methods

    /// <summary>
    /// An item is open if it is neither cancelled nor delivered
    /// </summary>
    [Fact]
    public void ItemIsOpenUntilCancelledOrDelivered()
    {
        Assert.True(OrderItemRules.IsOpen(false, null));
        Assert.False(OrderItemRules.IsOpen(true, null));
        Assert.False(OrderItemRules.IsOpen(false, DateTimeOffset.UnixEpoch));
        Assert.False(OrderItemRules.IsOpen(true, DateTimeOffset.UnixEpoch));
    }

    /// <summary>
    /// Every volume that is not received can be ordered, also if it is already ordered
    /// </summary>
    /// <param name="status">Status of the volume</param>
    /// <param name="expected">Whether the volume can be ordered</param>
    [Theory]
    [InlineData(VolumeStatus.NotOwned, true)]
    [InlineData(VolumeStatus.Wishlist, true)]
    [InlineData(VolumeStatus.Ordered, true)]
    [InlineData(VolumeStatus.Received, false)]
    public void OnlyReceivedVolumesCannotBeOrdered(VolumeStatus status, bool expected)
    {
        Assert.Equal(expected, OrderItemRules.CanBeOrdered(status));
    }

    /// <summary>
    /// A cancellation only changes an ordered volume without another open item
    /// </summary>
    /// <param name="status">Status before the cancellation</param>
    /// <param name="hasOtherOpenItem">Whether another item is open</param>
    /// <param name="expected">Expected status</param>
    [Theory]
    [InlineData(VolumeStatus.NotOwned, false, VolumeStatus.NotOwned)]
    [InlineData(VolumeStatus.NotOwned, true, VolumeStatus.NotOwned)]
    [InlineData(VolumeStatus.Wishlist, false, VolumeStatus.Wishlist)]
    [InlineData(VolumeStatus.Wishlist, true, VolumeStatus.Wishlist)]
    [InlineData(VolumeStatus.Ordered, false, VolumeStatus.Wishlist)]
    [InlineData(VolumeStatus.Ordered, true, VolumeStatus.Ordered)]
    [InlineData(VolumeStatus.Received, false, VolumeStatus.Received)]
    [InlineData(VolumeStatus.Received, true, VolumeStatus.Received)]
    public void CancellationResetsOnlyOrderedVolumes(VolumeStatus status, bool hasOtherOpenItem, VolumeStatus expected)
    {
        Assert.Equal(expected, OrderItemRules.GetStatusAfterCancellation(status, hasOtherOpenItem));
    }

    #endregion // Methods
}