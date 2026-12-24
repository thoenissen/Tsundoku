using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Client.Tests.Features.Volumes;

/// <summary>
/// Tests the rule that derives whether a volume is pre-ordered
/// </summary>
public sealed class VolumePreOrderTests
{
    #region Fields

    /// <summary>
    /// Current date
    /// </summary>
    private static readonly DateOnly _today = new(2026, 12, 24);

    #endregion // Fields

    #region Methods

    /// <summary>
    /// Only an ordered volume that is released after today is pre-ordered
    /// </summary>
    /// <param name="status">Status of the volume</param>
    /// <param name="daysUntilRelease">Days from today until the release, or <see langword="null"/> if the release date is unknown</param>
    /// <param name="expected">Whether the volume is expected to be pre-ordered</param>
    [Theory]
    [InlineData(VolumeStatus.Ordered, 1, true)]
    [InlineData(VolumeStatus.Ordered, 0, false)]
    [InlineData(VolumeStatus.Ordered, -1, false)]
    [InlineData(VolumeStatus.Ordered, null, false)]
    [InlineData(VolumeStatus.NotOwned, 1, false)]
    [InlineData(VolumeStatus.Wishlist, 1, false)]
    [InlineData(VolumeStatus.Received, 1, false)]
    public void OrderedVolumeIsPreOrderedUntilRelease(VolumeStatus status, int? daysUntilRelease, bool expected)
    {
        DateOnly? releaseDate = daysUntilRelease == null
                                    ? null
                                    : _today.AddDays(daysUntilRelease.Value);

        Assert.Equal(expected, VolumePreOrder.IsPreOrdered(status, releaseDate, _today));
    }

    #endregion // Methods
}