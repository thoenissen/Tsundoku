using Tsundoku.Data.Entities;
using Tsundoku.Shared.Features.Account;
using Tsundoku.Shared.Features.Orders;
using Tsundoku.Shared.Features.Progress;
using Tsundoku.Shared.Features.Scan;
using Tsundoku.Shared.Features.Series;
using Tsundoku.Shared.Features.Volumes;

using SeriesEntity = Tsundoku.Data.Entities.Series;

namespace Tsundoku.Server.Features.Sync;

/// <summary>
/// Maps synchronized entities to the DTOs of the change feed
/// </summary>
public static class SyncDtoMapper
{
    #region Methods

    /// <summary>
    /// Maps a series
    /// </summary>
    /// <param name="series">Series</param>
    /// <returns>The DTO</returns>
    public static SeriesDto ToDto(SeriesEntity series)
    {
        return new SeriesDto
               {
                   Id = series.Id,
                   Version = series.Version,
                   IsDeleted = series.IsDeleted,
                   AniListMediaId = series.AniListMediaId,
                   Type = series.Type,
                   TitleRomaji = series.TitleRomaji,
                   TitleEnglish = series.TitleEnglish,
                   TitleNative = series.TitleNative,
                   CoverImageId = series.CoverImageId,
                   AniListVolumeCount = series.AniListVolumeCount,
                   PublicationStatus = series.PublicationStatus
               };
    }

    /// <summary>
    /// Maps an edition
    /// </summary>
    /// <param name="edition">Edition</param>
    /// <returns>The DTO</returns>
    public static EditionDto ToDto(Edition edition)
    {
        return new EditionDto
               {
                   Id = edition.Id,
                   Version = edition.Version,
                   IsDeleted = edition.IsDeleted,
                   SeriesId = edition.SeriesId,
                   Name = edition.Name,
                   Language = edition.Language,
                   Publisher = edition.Publisher,
                   IsSpecialEdition = edition.IsSpecialEdition
               };
    }

    /// <summary>
    /// Maps a volume
    /// </summary>
    /// <param name="volume">Volume</param>
    /// <returns>The DTO</returns>
    public static VolumeDto ToDto(Volume volume)
    {
        return new VolumeDto
               {
                   Id = volume.Id,
                   Version = volume.Version,
                   IsDeleted = volume.IsDeleted,
                   EditionId = volume.EditionId,
                   Number = volume.Number,
                   Label = volume.Label,
                   Isbn = volume.Isbn,
                   ReleaseDate = volume.ReleaseDate,
                   ListPrice = volume.ListPrice,
                   CoverImageId = volume.CoverImageId,
                   Status = volume.Status,
                   ReceivedAt = volume.ReceivedAt
               };
    }

    /// <summary>
    /// Maps an order
    /// </summary>
    /// <param name="order">Order</param>
    /// <returns>The DTO</returns>
    public static OrderDto ToDto(Order order)
    {
        return new OrderDto
               {
                   Id = order.Id,
                   Version = order.Version,
                   IsDeleted = order.IsDeleted,
                   Shop = order.Shop,
                   OrderDate = order.OrderDate,
                   Url = order.Url,
                   OrderNumber = order.OrderNumber
               };
    }

    /// <summary>
    /// Maps an order item
    /// </summary>
    /// <param name="item">Order item</param>
    /// <returns>The DTO</returns>
    public static OrderItemDto ToDto(OrderItem item)
    {
        return new OrderItemDto
               {
                   Id = item.Id,
                   Version = item.Version,
                   IsDeleted = item.IsDeleted,
                   OrderId = item.OrderId,
                   VolumeId = item.VolumeId,
                   Price = item.Price,
                   ExpectedDeliveryDate = item.ExpectedDeliveryDate,
                   IsCancelled = item.IsCancelled,
                   DeliveredAt = item.DeliveredAt
               };
    }

    /// <summary>
    /// Maps the reading progress of a user
    /// </summary>
    /// <param name="progress">Reading progress</param>
    /// <returns>The DTO</returns>
    public static ReadingProgressDto ToDto(ReadingProgress progress)
    {
        return new ReadingProgressDto
               {
                   Id = progress.Id,
                   Version = progress.Version,
                   IsDeleted = progress.IsDeleted,
                   UserId = progress.UserId,
                   AniListMediaId = progress.AniListMediaId,
                   ProgressVolumes = progress.ProgressVolumes,
                   ProgressChapters = progress.ProgressChapters,
                   ListStatus = progress.ListStatus
               };
    }

    /// <summary>
    /// Maps the manual read state of a user
    /// </summary>
    /// <param name="readOverride">Manual read state</param>
    /// <returns>The DTO</returns>
    public static VolumeReadOverrideDto ToDto(VolumeReadOverride readOverride)
    {
        return new VolumeReadOverrideDto
               {
                   Id = readOverride.Id,
                   Version = readOverride.Version,
                   IsDeleted = readOverride.IsDeleted,
                   UserId = readOverride.UserId,
                   VolumeId = readOverride.VolumeId,
                   IsRead = readOverride.IsRead
               };
    }

    /// <summary>
    /// Maps an unresolved scan
    /// </summary>
    /// <param name="scan">Unresolved scan</param>
    /// <returns>The DTO</returns>
    public static UnresolvedScanDto ToDto(UnresolvedScan scan)
    {
        return new UnresolvedScanDto
               {
                   Id = scan.Id,
                   Version = scan.Version,
                   IsDeleted = scan.IsDeleted,
                   Isbn = scan.Isbn,
                   ScannedAt = scan.ScannedAt,
                   ResolvedVolumeId = scan.ResolvedVolumeId
               };
    }

    /// <summary>
    /// Maps the values of a user that all users may see
    /// </summary>
    /// <param name="user">User</param>
    /// <returns>The DTO</returns>
    public static UserDto ToDto(AppUser user)
    {
        return new UserDto
               {
                   Id = user.Id,
                   Version = user.Version,
                   IsDeleted = user.IsDeleted,
                   DisplayName = user.DisplayName,
                   AvatarImageId = user.AniListAvatarImageId
               };
    }

    #endregion // Methods
}