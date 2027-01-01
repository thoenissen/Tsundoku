using Tsundoku.Shared.Features.Orders;
using Tsundoku.Shared.Features.Progress;
using Tsundoku.Shared.Features.Scan;
using Tsundoku.Shared.Features.Series;
using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Server.Tests.Features.Sync;

/// <summary>
/// Creates commands with valid values
/// </summary>
public static class SyncCommandFactory
{
    #region Methods

    /// <summary>
    /// Creates a command that creates a series
    /// </summary>
    /// <param name="aniListMediaId">Identifier of the medium on AniList</param>
    /// <returns>The command</returns>
    public static CreateSeriesCommand CreateSeries(int aniListMediaId = 1)
    {
        return new CreateSeriesCommand
               {
                   EntityId = Guid.CreateVersion7(),
                   BaseVersion = 0,
                   AniListMediaId = aniListMediaId,
                   Type = SeriesType.Manga,
                   TitleRomaji = "Series"
               };
    }

    /// <summary>
    /// Creates a command that changes the title of a series
    /// </summary>
    /// <param name="seriesId">Identifier of the series</param>
    /// <param name="baseVersion">Version the command is based on</param>
    /// <param name="title">New title</param>
    /// <returns>The command</returns>
    public static UpdateSeriesCommand UpdateSeries(Guid seriesId, long baseVersion, string title = "Changed series")
    {
        return new UpdateSeriesCommand
               {
                   EntityId = seriesId,
                   BaseVersion = baseVersion,
                   Type = SeriesType.Manga,
                   TitleRomaji = title
               };
    }

    /// <summary>
    /// Creates a command that deletes a series
    /// </summary>
    /// <param name="seriesId">Identifier of the series</param>
    /// <param name="baseVersion">Version the command is based on</param>
    /// <returns>The command</returns>
    public static DeleteSeriesCommand DeleteSeries(Guid seriesId, long baseVersion = 1)
    {
        return new DeleteSeriesCommand
               {
                   EntityId = seriesId,
                   BaseVersion = baseVersion
               };
    }

    /// <summary>
    /// Creates a command that assigns, replaces or removes the cover of a series
    /// </summary>
    /// <param name="seriesId">Identifier of the series</param>
    /// <param name="baseVersion">Version the command is based on</param>
    /// <param name="coverImageId">Identifier of the cover image, or <see langword="null"/> to remove the cover</param>
    /// <returns>The command</returns>
    public static SetSeriesCoverCommand SetSeriesCover(Guid seriesId, long baseVersion, Guid? coverImageId)
    {
        return new SetSeriesCoverCommand
               {
                   EntityId = seriesId,
                   BaseVersion = baseVersion,
                   CoverImageId = coverImageId
               };
    }

    /// <summary>
    /// Creates a command that creates an edition
    /// </summary>
    /// <param name="seriesId">Identifier of the series</param>
    /// <returns>The command</returns>
    public static CreateEditionCommand CreateEdition(Guid seriesId)
    {
        return new CreateEditionCommand
               {
                   EntityId = Guid.CreateVersion7(),
                   BaseVersion = 0,
                   SeriesId = seriesId,
                   Name = "Edition",
                   Language = EditionLanguage.De
               };
    }

    /// <summary>
    /// Creates a command that changes the name of an edition
    /// </summary>
    /// <param name="editionId">Identifier of the edition</param>
    /// <param name="baseVersion">Version the command is based on</param>
    /// <returns>The command</returns>
    public static UpdateEditionCommand UpdateEdition(Guid editionId, long baseVersion)
    {
        return new UpdateEditionCommand
               {
                   EntityId = editionId,
                   BaseVersion = baseVersion,
                   Name = "Changed edition",
                   Language = EditionLanguage.De
               };
    }

    /// <summary>
    /// Creates a command that deletes an edition
    /// </summary>
    /// <param name="editionId">Identifier of the edition</param>
    /// <param name="baseVersion">Version the command is based on</param>
    /// <returns>The command</returns>
    public static DeleteEditionCommand DeleteEdition(Guid editionId, long baseVersion = 1)
    {
        return new DeleteEditionCommand
               {
                   EntityId = editionId,
                   BaseVersion = baseVersion
               };
    }

    /// <summary>
    /// Creates a command that creates a volume
    /// </summary>
    /// <param name="editionId">Identifier of the edition</param>
    /// <param name="number">Number of the volume</param>
    /// <param name="isbn">ISBN of the volume</param>
    /// <returns>The command</returns>
    public static CreateVolumeCommand CreateVolume(Guid editionId, decimal number = 1, string? isbn = null)
    {
        return new CreateVolumeCommand
               {
                   EntityId = Guid.CreateVersion7(),
                   BaseVersion = 0,
                   EditionId = editionId,
                   Number = number,
                   Isbn = isbn
               };
    }

    /// <summary>
    /// Creates a command that changes the number and ISBN of a volume
    /// </summary>
    /// <param name="volumeId">Identifier of the volume</param>
    /// <param name="baseVersion">Version the command is based on</param>
    /// <param name="number">New number</param>
    /// <param name="isbn">New ISBN</param>
    /// <returns>The command</returns>
    public static UpdateVolumeCommand UpdateVolume(Guid volumeId, long baseVersion, decimal number = 5, string? isbn = null)
    {
        return new UpdateVolumeCommand
               {
                   EntityId = volumeId,
                   BaseVersion = baseVersion,
                   Number = number,
                   Isbn = isbn
               };
    }

    /// <summary>
    /// Creates a command that deletes a volume
    /// </summary>
    /// <param name="volumeId">Identifier of the volume</param>
    /// <param name="baseVersion">Version the command is based on</param>
    /// <returns>The command</returns>
    public static DeleteVolumeCommand DeleteVolume(Guid volumeId, long baseVersion = 1)
    {
        return new DeleteVolumeCommand
               {
                   EntityId = volumeId,
                   BaseVersion = baseVersion
               };
    }

    /// <summary>
    /// Creates a command that changes the status of a volume
    /// </summary>
    /// <param name="volumeId">Identifier of the volume</param>
    /// <param name="baseVersion">Version the command is based on</param>
    /// <param name="status">New status</param>
    /// <returns>The command</returns>
    public static SetVolumeStatusCommand SetStatus(Guid volumeId, long baseVersion, VolumeStatus status)
    {
        return new SetVolumeStatusCommand
               {
                   EntityId = volumeId,
                   BaseVersion = baseVersion,
                   Status = status
               };
    }

    /// <summary>
    /// Creates a command that assigns, replaces or removes the cover of a volume
    /// </summary>
    /// <param name="volumeId">Identifier of the volume</param>
    /// <param name="baseVersion">Version the command is based on</param>
    /// <param name="coverImageId">Identifier of the cover image, or <see langword="null"/> to remove the cover</param>
    /// <returns>The command</returns>
    public static SetVolumeCoverCommand SetCover(Guid volumeId, long baseVersion, Guid? coverImageId)
    {
        return new SetVolumeCoverCommand
               {
                   EntityId = volumeId,
                   BaseVersion = baseVersion,
                   CoverImageId = coverImageId
               };
    }

    /// <summary>
    /// Creates a command that marks a volume as received
    /// </summary>
    /// <param name="volumeId">Identifier of the volume</param>
    /// <param name="baseVersion">Version the command is based on</param>
    /// <returns>The command</returns>
    public static MarkVolumeReceivedCommand MarkVolumeReceived(Guid volumeId, long baseVersion)
    {
        return new MarkVolumeReceivedCommand
               {
                   EntityId = volumeId,
                   BaseVersion = baseVersion
               };
    }

    /// <summary>
    /// Creates a command that sets, changes or removes the manual read state of a user
    /// </summary>
    /// <param name="userId">Identifier of the user</param>
    /// <param name="volumeId">Identifier of the volume</param>
    /// <param name="isRead">Whether the user has read the volume, or <see langword="null"/> to remove the read state</param>
    /// <param name="id">Identifier of the read state, or <see langword="null"/> to generate one</param>
    /// <param name="baseVersion">Version the command is based on</param>
    /// <returns>The command</returns>
    public static SetVolumeReadOverrideCommand SetReadOverride(Guid userId, Guid volumeId, bool? isRead, Guid? id = null, long baseVersion = 0)
    {
        return new SetVolumeReadOverrideCommand
               {
                   EntityId = id ?? Guid.CreateVersion7(),
                   BaseVersion = baseVersion,
                   UserId = userId,
                   VolumeId = volumeId,
                   IsRead = isRead
               };
    }

    /// <summary>
    /// Creates the values of an item that is created together with its order
    /// </summary>
    /// <param name="volumeId">Identifier of the ordered volume</param>
    /// <param name="id">Identifier of the item, or <see langword="null"/> to generate one</param>
    /// <returns>The values</returns>
    public static CreateOrderItem OrderItem(Guid volumeId, Guid? id = null)
    {
        return new CreateOrderItem
               {
                   Id = id ?? Guid.CreateVersion7(),
                   VolumeId = volumeId
               };
    }

    /// <summary>
    /// Creates a command that creates an order
    /// </summary>
    /// <param name="items">Items of the order</param>
    /// <returns>The command</returns>
    public static CreateOrderCommand CreateOrder(params CreateOrderItem[] items)
    {
        return new CreateOrderCommand
               {
                   EntityId = Guid.CreateVersion7(),
                   BaseVersion = 0,
                   Shop = "Shop",
                   OrderDate = new DateOnly(2026, 12, 1),
                   Items = items
               };
    }

    /// <summary>
    /// Creates a command that changes every value of an order
    /// </summary>
    /// <param name="orderId">Identifier of the order</param>
    /// <param name="baseVersion">Version the command is based on</param>
    /// <param name="url">New address</param>
    /// <param name="orderNumber">New order number</param>
    /// <returns>The command</returns>
    public static UpdateOrderCommand UpdateOrder(Guid orderId, long baseVersion, string? url = null, string? orderNumber = null)
    {
        return new UpdateOrderCommand
               {
                   EntityId = orderId,
                   BaseVersion = baseVersion,
                   Shop = "Changed shop",
                   OrderDate = new DateOnly(2026, 12, 2),
                   Url = url,
                   OrderNumber = orderNumber
               };
    }

    /// <summary>
    /// Creates a command that adds a volume to an order
    /// </summary>
    /// <param name="orderId">Identifier of the order</param>
    /// <param name="volumeId">Identifier of the volume</param>
    /// <param name="id">Identifier of the item, or <see langword="null"/> to generate one</param>
    /// <returns>The command</returns>
    public static AddOrderItemCommand AddOrderItem(Guid orderId, Guid volumeId, Guid? id = null)
    {
        return new AddOrderItemCommand
               {
                   EntityId = id ?? Guid.CreateVersion7(),
                   BaseVersion = 0,
                   OrderId = orderId,
                   VolumeId = volumeId
               };
    }

    /// <summary>
    /// Creates a command that changes every value of an order item
    /// </summary>
    /// <param name="itemId">Identifier of the item</param>
    /// <param name="baseVersion">Version the command is based on</param>
    /// <param name="price">New price</param>
    /// <param name="expectedDeliveryDate">New expected delivery date</param>
    /// <returns>The command</returns>
    public static UpdateOrderItemCommand UpdateOrderItem(Guid itemId, long baseVersion, decimal? price = null, DateOnly? expectedDeliveryDate = null)
    {
        return new UpdateOrderItemCommand
               {
                   EntityId = itemId,
                   BaseVersion = baseVersion,
                   Price = price,
                   ExpectedDeliveryDate = expectedDeliveryDate
               };
    }

    /// <summary>
    /// Creates a command that cancels an order item
    /// </summary>
    /// <param name="itemId">Identifier of the item</param>
    /// <param name="baseVersion">Version the command is based on</param>
    /// <returns>The command</returns>
    public static CancelOrderItemCommand CancelOrderItem(Guid itemId, long baseVersion)
    {
        return new CancelOrderItemCommand
               {
                   EntityId = itemId,
                   BaseVersion = baseVersion
               };
    }

    /// <summary>
    /// Creates a command that deletes an order
    /// </summary>
    /// <param name="orderId">Identifier of the order</param>
    /// <param name="baseVersion">Version the command is based on</param>
    /// <returns>The command</returns>
    public static DeleteOrderCommand DeleteOrder(Guid orderId, long baseVersion = 1)
    {
        return new DeleteOrderCommand
               {
                   EntityId = orderId,
                   BaseVersion = baseVersion
               };
    }

    /// <summary>
    /// Creates a command that stores an unresolved scan
    /// </summary>
    /// <param name="isbn">Scanned ISBN</param>
    /// <param name="scannedAt">Point in time of the scan, or <see langword="null"/> for a fixed one</param>
    /// <returns>The command with a new identifier of the scan</returns>
    /// <remarks>
    /// The fixed point in time has whole seconds: the database stores fewer digits than .NET, so the current time would be rounded.
    /// </remarks>
    public static CreateUnresolvedScanCommand CreateUnresolvedScan(string isbn, DateTimeOffset? scannedAt = null)
    {
        return new CreateUnresolvedScanCommand
               {
                   EntityId = Guid.CreateVersion7(),
                   BaseVersion = 0,
                   Isbn = isbn,
                   ScannedAt = scannedAt ?? new DateTimeOffset(2026, 12, 20, 9, 30, 0, TimeSpan.Zero)
               };
    }

    /// <summary>
    /// Creates a command that resolves an unresolved scan
    /// </summary>
    /// <param name="scanId">Identifier of the scan</param>
    /// <param name="volumeId">Identifier of the volume with its ISBN</param>
    /// <param name="baseVersion">Version the command is based on</param>
    /// <returns>The command</returns>
    public static ResolveUnresolvedScanCommand ResolveUnresolvedScan(Guid scanId, Guid volumeId, long baseVersion = 1)
    {
        return new ResolveUnresolvedScanCommand
               {
                   EntityId = scanId,
                   BaseVersion = baseVersion,
                   VolumeId = volumeId
               };
    }

    /// <summary>
    /// Creates a command that dismisses an unresolved scan
    /// </summary>
    /// <param name="scanId">Identifier of the scan</param>
    /// <param name="baseVersion">Version the command is based on</param>
    /// <returns>The command</returns>
    public static DismissUnresolvedScanCommand DismissUnresolvedScan(Guid scanId, long baseVersion = 1)
    {
        return new DismissUnresolvedScanCommand
               {
                   EntityId = scanId,
                   BaseVersion = baseVersion
               };
    }

    #endregion // Methods
}