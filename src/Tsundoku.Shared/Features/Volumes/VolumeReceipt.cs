namespace Tsundoku.Shared.Features.Volumes;

/// <summary>
/// Derives the point in time at which a volume was received from its status
/// </summary>
/// <remarks>
/// The client applies status changes before the server confirms them, so both sides use the same rule.
/// </remarks>
public static class VolumeReceipt
{
    #region Methods

    /// <summary>
    /// Gets the point in time of the receipt after a status change
    /// </summary>
    /// <param name="currentStatus">Status before the change</param>
    /// <param name="receivedAt">Point in time of the receipt before the change</param>
    /// <param name="newStatus">Status after the change</param>
    /// <param name="now">Point in time of the change</param>
    /// <returns>
    /// <paramref name="now"/> if the volume becomes received, <paramref name="receivedAt"/> if it stays received;
    /// otherwise <see langword="null"/>
    /// </returns>
    public static DateTimeOffset? GetReceivedAt(VolumeStatus currentStatus, DateTimeOffset? receivedAt, VolumeStatus newStatus, DateTimeOffset now)
    {
        if (newStatus != VolumeStatus.Received)
        {
            return null;
        }

        return currentStatus == VolumeStatus.Received
                   ? receivedAt
                   : now;
    }

    #endregion // Methods
}