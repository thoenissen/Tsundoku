using Tsundoku.Client.Features.Volumes;
using Tsundoku.Client.Tests.Features.Sync;
using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Client.Tests.Features.Volumes;

/// <summary>
/// Tests the commands that receive a volume and undo the receipt
/// </summary>
public sealed class VolumeCommandsTests
{
    #region Fields

    /// <summary>
    /// Volume in a version other than the first one
    /// </summary>
    private readonly VolumeDto _volume = SyncTestData.CreateVolume(SyncTestData.CreateEdition(SyncTestData.CreateSeries())) with
                                                                                                                            {
                                                                                                                                Version = 7
                                                                                                                            };

    #endregion // Fields

    #region Methods

    /// <summary>
    /// The receipt is based on the version of the volume
    /// </summary>
    [Fact]
    public void ReceiptRefersToVolume()
    {
        var command = VolumeCommands.MarkReceived(_volume);

        Assert.Equal((_volume.Id, 7L), (command.EntityId, command.BaseVersion));
    }

    /// <summary>
    /// The previous status is restored with one command if no order item was delivered or if this status reopens the item anyway
    /// </summary>
    /// <param name="previousStatus">Status before the receipt</param>
    /// <param name="hasDeliveredItem">Whether the receipt has delivered an order item</param>
    [Theory]
    [InlineData(VolumeStatus.Ordered, true)]
    [InlineData(VolumeStatus.Ordered, false)]
    [InlineData(VolumeStatus.Wishlist, false)]
    [InlineData(VolumeStatus.NotOwned, false)]
    public void UndoRestoresStatus(VolumeStatus previousStatus, bool hasDeliveredItem)
    {
        var command = Assert.IsType<SetVolumeStatusCommand>(Assert.Single(VolumeCommands.UndoReceipt(_volume, previousStatus, hasDeliveredItem)));

        Assert.Equal((_volume.Id, 7L, previousStatus), (command.EntityId, command.BaseVersion, command.Status));
    }

    /// <summary>
    /// A delivered item is reopened by the status ordered before another status is restored
    /// </summary>
    /// <param name="previousStatus">Status before the receipt</param>
    [Theory]
    [InlineData(VolumeStatus.Wishlist)]
    [InlineData(VolumeStatus.NotOwned)]
    public void UndoReopensItemBeforeRestoringOtherStatus(VolumeStatus previousStatus)
    {
        var commands = VolumeCommands.UndoReceipt(_volume, previousStatus, true);

        Assert.Equal([(_volume.Id, 7L, VolumeStatus.Ordered), (_volume.Id, 8L, previousStatus)],
                     commands.Cast<SetVolumeStatusCommand>().Select(command => (command.EntityId, command.BaseVersion, command.Status)));
        Assert.NotEqual(commands[0].CommandId, commands[1].CommandId);
    }

    #endregion // Methods
}