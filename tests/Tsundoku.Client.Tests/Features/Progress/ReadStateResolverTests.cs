using System.Globalization;

using Tsundoku.Client.Tests.Features.Sync;
using Tsundoku.Shared.Features.Progress;

namespace Tsundoku.Client.Tests.Features.Progress;

/// <summary>
/// Tests how the read state of a volume is derived
/// </summary>
public sealed class ReadStateResolverTests
{
    #region Methods

    /// <summary>
    /// Without an override, the number of the volume, the number of volumes read and the status on the list decide
    /// </summary>
    /// <param name="number">Number of the volume</param>
    /// <param name="progressVolumes">Number of volumes read</param>
    /// <param name="status">Status on the list</param>
    /// <param name="expected">Expected read state</param>
    [Theory]
    [InlineData("1", 2, ReadingListStatus.Current, ReadState.Read)]
    [InlineData("2", 2, ReadingListStatus.Current, ReadState.Read)]
    [InlineData("3", 2, ReadingListStatus.Current, ReadState.CurrentlyReading)]
    [InlineData("4", 2, ReadingListStatus.Current, ReadState.Unread)]
    [InlineData("2", 2, null, ReadState.Read)]
    [InlineData("2", 2, ReadingListStatus.Dropped, ReadState.Read)]
    [InlineData("3", 2, null, ReadState.Unread)]
    [InlineData("3", 2, ReadingListStatus.Planning, ReadState.Unread)]
    [InlineData("3", 2, ReadingListStatus.Dropped, ReadState.Unread)]
    [InlineData("3", 2, ReadingListStatus.Paused, ReadState.Unread)]
    [InlineData("2.5", 2, ReadingListStatus.Current, ReadState.Unread)]
    [InlineData("2.5", 3, ReadingListStatus.Current, ReadState.Read)]
    [InlineData("1", 0, ReadingListStatus.Current, ReadState.CurrentlyReading)]
    [InlineData("1", 0, ReadingListStatus.Planning, ReadState.Unread)]
    public void ProgressDecides(string number, int progressVolumes, ReadingListStatus? status, ReadState expected)
    {
        Assert.Equal(expected, Resolve(number, CreateProgress(progressVolumes, status), null));
    }

    /// <summary>
    /// Every volume of a completed series is read, also while the user reads it again and whatever the number of volumes read is
    /// </summary>
    /// <param name="status">Status on the list</param>
    /// <param name="number">Number of the volume</param>
    /// <param name="progressVolumes">Number of volumes read</param>
    [Theory]
    [InlineData(ReadingListStatus.Completed, "0", 0)]
    [InlineData(ReadingListStatus.Completed, "1", 0)]
    [InlineData(ReadingListStatus.Completed, "3", 2)]
    [InlineData(ReadingListStatus.Completed, "99.5", 2)]
    [InlineData(ReadingListStatus.Repeating, "0", 0)]
    [InlineData(ReadingListStatus.Repeating, "1", 0)]
    [InlineData(ReadingListStatus.Repeating, "3", 2)]
    [InlineData(ReadingListStatus.Repeating, "99.5", 2)]
    public void CompletedSeriesIsRead(ReadingListStatus status, string number, int progressVolumes)
    {
        Assert.Equal(ReadState.Read, Resolve(number, CreateProgress(progressVolumes, status), null));
    }

    /// <summary>
    /// Volume 0 is not read before the first volume
    /// </summary>
    /// <param name="progressVolumes">Number of volumes read</param>
    /// <param name="status">Status on the list</param>
    /// <param name="expected">Expected read state</param>
    [Theory]
    [InlineData(0, ReadingListStatus.Planning, ReadState.Unread)]
    [InlineData(0, ReadingListStatus.Current, ReadState.Unread)]
    [InlineData(0, null, ReadState.Unread)]
    [InlineData(1, ReadingListStatus.Current, ReadState.Read)]
    public void VolumeZeroNeedsProgress(int progressVolumes, ReadingListStatus? status, ReadState expected)
    {
        Assert.Equal(expected, Resolve("0", CreateProgress(progressVolumes, status), null));
    }

    /// <summary>
    /// Without progress and override, every volume is unread
    /// </summary>
    /// <param name="number">Number of the volume</param>
    [Theory]
    [InlineData("0")]
    [InlineData("1")]
    public void MissingProgressIsUnread(string number)
    {
        Assert.Equal(ReadState.Unread, Resolve(number, null, null));
    }

    /// <summary>
    /// An override decides before every other rule, in both directions
    /// </summary>
    /// <param name="isRead">Value of the override</param>
    /// <param name="expected">Expected read state</param>
    [Theory]
    [InlineData(true, ReadState.Read)]
    [InlineData(false, ReadState.Unread)]
    public void OverrideTakesPrecedence(bool isRead, ReadState expected)
    {
        ReadingProgressDto?[] progress = [
                                             null,
                                             CreateProgress(0, ReadingListStatus.Planning),
                                             CreateProgress(0, ReadingListStatus.Current),
                                             CreateProgress(5, ReadingListStatus.Current),
                                             CreateProgress(5, ReadingListStatus.Completed),
                                             CreateProgress(0, ReadingListStatus.Repeating)
                                         ];

        Assert.All(progress, entry => Assert.Equal(expected, Resolve("1", entry, isRead)));
    }

    /// <summary>
    /// Creates the progress of a user
    /// </summary>
    /// <param name="progressVolumes">Number of volumes read</param>
    /// <param name="status">Status on the list</param>
    /// <returns>The progress</returns>
    private static ReadingProgressDto CreateProgress(int progressVolumes, ReadingListStatus? status)
    {
        return SyncTestData.CreateReadingProgress(Guid.CreateVersion7()) with
                                                                         {
                                                                             ProgressVolumes = progressVolumes,
                                                                             ListStatus = status
                                                                         };
    }

    /// <summary>
    /// Derives the read state
    /// </summary>
    /// <param name="number">Number of the volume, because an attribute cannot contain a decimal</param>
    /// <param name="progress">Progress</param>
    /// <param name="isRead">Value of the override, or <see langword="null"/> if there is none</param>
    /// <returns>The read state</returns>
    private static ReadState Resolve(string number, ReadingProgressDto? progress, bool? isRead)
    {
        return ReadStateResolver.Resolve(decimal.Parse(number, CultureInfo.InvariantCulture),
                                         progress,
                                         isRead is { } value
                                             ? SyncTestData.CreateReadOverride(Guid.CreateVersion7(), Guid.CreateVersion7(), value)
                                             : null);
    }

    #endregion // Methods
}