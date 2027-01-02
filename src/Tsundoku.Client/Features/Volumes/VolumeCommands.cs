using Tsundoku.Shared.Features.Progress;
using Tsundoku.Shared.Features.Sync;
using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Client.Features.Volumes;

/// <summary>
/// Builds the commands that change a volume
/// </summary>
/// <remarks>
/// Every command is based on the version of the volume the user has seen, so that the server recognizes a conflict.
/// </remarks>
public static class VolumeCommands
{
    #region Methods

    /// <summary>
    /// Creates the command that replaces the values of a volume except its status and its cover
    /// </summary>
    /// <param name="volume">Volume in the version the user has seen</param>
    /// <param name="input">Valid input</param>
    /// <returns>The command</returns>
    public static UpdateVolumeCommand Update(VolumeDto volume, VolumeInput input)
    {
        return new UpdateVolumeCommand
               {
                   EntityId = volume.Id,
                   BaseVersion = volume.Version,
                   Number = input.ParseNumber() ?? volume.Number,
                   Label = input.ParseLabel(),
                   Isbn = input.ParseIsbn(),
                   ReleaseDate = input.ReleaseDate,
                   ListPrice = input.ParseListPrice()
               };
    }

    /// <summary>
    /// Creates the command that assigns an ISBN to a volume, which keeps all its other values and only gets a release date if it has none
    /// </summary>
    /// <param name="volume">Volume in the version the user has seen</param>
    /// <param name="isbn">ISBN-13 without separators</param>
    /// <param name="releaseDate">Release date for a volume without one, or <see langword="null"/> if there is none</param>
    /// <returns>The command</returns>
    public static UpdateVolumeCommand AssignIsbn(VolumeDto volume, string isbn, DateOnly? releaseDate)
    {
        return new UpdateVolumeCommand
               {
                   EntityId = volume.Id,
                   BaseVersion = volume.Version,
                   Number = volume.Number,
                   Label = volume.Label,
                   Isbn = isbn,
                   ReleaseDate = volume.ReleaseDate ?? releaseDate,
                   ListPrice = volume.ListPrice
               };
    }

    /// <summary>
    /// Creates the command that changes the status of a volume
    /// </summary>
    /// <param name="volume">Volume in the version the user has seen</param>
    /// <param name="status">New status</param>
    /// <returns>The command</returns>
    public static SetVolumeStatusCommand SetStatus(VolumeDto volume, VolumeStatus status)
    {
        return new SetVolumeStatusCommand
               {
                   EntityId = volume.Id,
                   BaseVersion = volume.Version,
                   Status = status
               };
    }

    /// <summary>
    /// Creates the command that marks a volume as received
    /// </summary>
    /// <param name="volume">Volume in the version the user has seen</param>
    /// <returns>The command</returns>
    public static MarkVolumeReceivedCommand MarkReceived(VolumeDto volume)
    {
        return new MarkVolumeReceivedCommand
               {
                   EntityId = volume.Id,
                   BaseVersion = volume.Version
               };
    }

    /// <summary>
    /// Creates the commands that undo the receipt of a volume, including the delivery of its order item
    /// </summary>
    /// <param name="volume">Received volume in the version the user has seen</param>
    /// <param name="previousStatus">Status before the receipt</param>
    /// <param name="hasDeliveredItem">Whether the receipt has delivered an order item</param>
    /// <returns>The commands in the order in which they are executed</returns>
    /// <remarks>
    /// Only the change from received to ordered reopens the order item. If the volume had another status, it therefore becomes ordered
    /// first, and the second command is based on the version that results from the first one.
    /// </remarks>
    public static IReadOnlyList<SyncCommand> UndoReceipt(VolumeDto volume, VolumeStatus previousStatus, bool hasDeliveredItem)
    {
        if (hasDeliveredItem == false || previousStatus == VolumeStatus.Ordered)
        {
            return [SetStatus(volume, previousStatus)];
        }

        return [
                   SetStatus(volume, VolumeStatus.Ordered),
                   SetStatus(volume, previousStatus) with
                                                     {
                                                         BaseVersion = volume.Version + 1
                                                     }
               ];
    }

    /// <summary>
    /// Creates the command that assigns, replaces or removes the cover of a volume
    /// </summary>
    /// <param name="volume">Volume in the version the user has seen</param>
    /// <param name="coverImageId">Identifier of a stored cover image, or <see langword="null"/> to remove the cover</param>
    /// <returns>The command</returns>
    public static SetVolumeCoverCommand SetCover(VolumeDto volume, Guid? coverImageId)
    {
        return new SetVolumeCoverCommand
               {
                   EntityId = volume.Id,
                   BaseVersion = volume.Version,
                   CoverImageId = coverImageId
               };
    }

    /// <summary>
    /// Creates the command that sets, changes or removes the manual read state of a user for a volume
    /// </summary>
    /// <param name="volume">Volume</param>
    /// <param name="userId">Identifier of the signed-in user</param>
    /// <param name="current">Manual read state in the version the user has seen, or <see langword="null"/> if there is none</param>
    /// <param name="isRead">Whether the user has read the volume, or <see langword="null"/> to use the progress on AniList again</param>
    /// <returns>The command</returns>
    public static SetVolumeReadOverrideCommand SetReadOverride(VolumeDto volume, Guid userId, VolumeReadOverrideDto? current, bool? isRead)
    {
        return new SetVolumeReadOverrideCommand
               {
                   EntityId = current?.Id ?? Guid.CreateVersion7(),
                   BaseVersion = current?.Version ?? 0,
                   UserId = userId,
                   VolumeId = volume.Id,
                   IsRead = isRead
               };
    }

    /// <summary>
    /// Creates the command that deletes a volume
    /// </summary>
    /// <param name="volume">Volume in the version the user has seen</param>
    /// <returns>The command</returns>
    public static DeleteVolumeCommand Delete(VolumeDto volume)
    {
        return new DeleteVolumeCommand
               {
                   EntityId = volume.Id,
                   BaseVersion = volume.Version
               };
    }

    #endregion // Methods
}