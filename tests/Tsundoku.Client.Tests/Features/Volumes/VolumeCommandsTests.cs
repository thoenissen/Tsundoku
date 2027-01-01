using Tsundoku.Client.Features.Volumes;
using Tsundoku.Client.Tests.Features.Sync;
using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Client.Tests.Features.Volumes;

/// <summary>
/// Tests the commands that receive a volume, undo the receipt and assign an ISBN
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

    /// <summary>
    /// Assigning an ISBN replaces a previous one and keeps all other values, which the command carries as well, also a release date the lookup knows differently
    /// </summary>
    [Fact]
    public void AssigningIsbnKeepsOtherValues()
    {
        var volume = _volume with
                             {
                                 Number = 2.5m,
                                 Label = "Label",
                                 Isbn = "9783551756367",
                                 ReleaseDate = new DateOnly(2026, 12, 15),
                                 ListPrice = 7.5m
                             };
        var command = VolumeCommands.AssignIsbn(volume, SyncTestData.Isbn, new DateOnly(2003, 4, 15));

        Assert.Equal((volume.Id, 7L, SyncTestData.Isbn), (command.EntityId, command.BaseVersion, command.Isbn));
        Assert.Equal((volume.Number, volume.Label, volume.ReleaseDate, volume.ListPrice), (command.Number, command.Label, command.ReleaseDate, command.ListPrice));
    }

    /// <summary>
    /// A volume without a release date gets the one that comes with the ISBN, if there is one
    /// </summary>
    [Fact]
    public void AssigningIsbnAddsMissingReleaseDate()
    {
        var volume = _volume with
                             {
                                 ReleaseDate = null
                             };
        var releaseDate = new DateOnly(2003, 4, 15);

        Assert.Equal(releaseDate, VolumeCommands.AssignIsbn(volume, SyncTestData.Isbn, releaseDate).ReleaseDate);
        Assert.Null(VolumeCommands.AssignIsbn(volume, SyncTestData.Isbn, null).ReleaseDate);
    }

    #endregion // Methods
}