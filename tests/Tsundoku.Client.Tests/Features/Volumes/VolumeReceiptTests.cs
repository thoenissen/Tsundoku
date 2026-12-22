using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Client.Tests.Features.Volumes;

/// <summary>
/// Tests how the point in time of the receipt follows the status of a volume
/// </summary>
public sealed class VolumeReceiptTests
{
    #region Fields

    /// <summary>
    /// Point in time of an earlier receipt
    /// </summary>
    private static readonly DateTimeOffset _receivedAt = new(2026, 12, 1, 8, 0, 0, TimeSpan.Zero);

    /// <summary>
    /// Point in time of the status change
    /// </summary>
    private static readonly DateTimeOffset _now = new(2026, 12, 20, 9, 30, 0, TimeSpan.Zero);

    #endregion // Fields

    #region Methods

    /// <summary>
    /// Becoming received sets the point in time
    /// </summary>
    /// <param name="currentStatus">Status before the change</param>
    [Theory]
    [InlineData(VolumeStatus.NotOwned)]
    [InlineData(VolumeStatus.Wishlist)]
    [InlineData(VolumeStatus.Ordered)]
    public void BecomingReceivedSetsPointInTime(VolumeStatus currentStatus)
    {
        Assert.Equal(_now, VolumeReceipt.GetReceivedAt(currentStatus, null, VolumeStatus.Received, _now));
    }

    /// <summary>
    /// Staying received keeps the point in time, also an unknown one
    /// </summary>
    [Fact]
    public void StayingReceivedKeepsPointInTime()
    {
        Assert.Equal(_receivedAt, VolumeReceipt.GetReceivedAt(VolumeStatus.Received, _receivedAt, VolumeStatus.Received, _now));
        Assert.Null(VolumeReceipt.GetReceivedAt(VolumeStatus.Received, null, VolumeStatus.Received, _now));
    }

    /// <summary>
    /// Leaving the received status clears the point in time
    /// </summary>
    /// <param name="newStatus">Status after the change</param>
    [Theory]
    [InlineData(VolumeStatus.NotOwned)]
    [InlineData(VolumeStatus.Wishlist)]
    [InlineData(VolumeStatus.Ordered)]
    public void LeavingReceivedClearsPointInTime(VolumeStatus newStatus)
    {
        Assert.Null(VolumeReceipt.GetReceivedAt(VolumeStatus.Received, _receivedAt, newStatus, _now));
    }

    #endregion // Methods
}