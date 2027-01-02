using Tsundoku.Shared.Features.Orders;
using Tsundoku.Shared.Features.Progress;
using Tsundoku.Shared.Features.Scan;
using Tsundoku.Shared.Features.Series;
using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Shared.Features.Sync;

/// <summary>
/// Checks the values of a command that do not depend on the stored collection
/// </summary>
public static class SyncCommandValidator
{
    #region Methods

    /// <summary>
    /// Checks a command
    /// </summary>
    /// <param name="command">Command</param>
    /// <returns><see langword="null"/> if the command is valid; otherwise <see cref="SyncCommandError.Invalid"/></returns>
    public static SyncCommandError? Validate(SyncCommand command)
    {
        var isValid = command.CommandId != Guid.Empty
                      && command.EntityId != Guid.Empty
                      && AreValuesValid(command);

        return isValid
                   ? null
                   : SyncCommandError.Invalid;
    }

    /// <summary>
    /// Checks the values specific to the type of a command
    /// </summary>
    /// <param name="command">Command</param>
    /// <returns><see langword="true"/> if the values are valid; <see langword="false"/> for an unknown type</returns>
    private static bool AreValuesValid(SyncCommand command)
    {
        return command switch
               {
                   CreateSeriesCommand create => create.AniListMediaId > 0 && create.CoverImageId != Guid.Empty && AreSeriesValuesValid(create),
                   SeriesDataCommand data => AreSeriesValuesValid(data),
                   SetSeriesCoverCommand cover => cover.CoverImageId != Guid.Empty,
                   CreateEditionCommand create => create.SeriesId != Guid.Empty && AreEditionValuesValid(create),
                   EditionDataCommand data => AreEditionValuesValid(data),
                   CreateVolumeCommand create => create.EditionId != Guid.Empty && AreVolumeValuesValid(create),
                   VolumeDataCommand data => AreVolumeValuesValid(data),
                   SetVolumeStatusCommand status => Enum.IsDefined(status.Status) && IsReceivedAtValid(status.ReceivedAt),
                   MarkVolumeReceivedCommand received => IsReceivedAtValid(received.ReceivedAt),
                   SetVolumeCoverCommand cover => cover.CoverImageId != Guid.Empty,
                   SetVolumeReadOverrideCommand readOverride => readOverride.UserId != Guid.Empty && readOverride.VolumeId != Guid.Empty,
                   CreateOrderCommand create => AreOrderValuesValid(create) && AreItemsValid(create.Items),
                   OrderDataCommand data => AreOrderValuesValid(data),
                   AddOrderItemCommand add => add.OrderId != Guid.Empty && add.VolumeId != Guid.Empty && IsPriceValid(add.Price),
                   OrderItemDataCommand data => IsPriceValid(data.Price),
                   CreateUnresolvedScanCommand create => create.Isbn != null && IsIsbnValid(create.Isbn) && create.ScannedAt != default,
                   ResolveUnresolvedScanCommand resolve => resolve.VolumeId != Guid.Empty,
                   DeleteSeriesCommand or DeleteEditionCommand or DeleteVolumeCommand or DeleteOrderCommand or CancelOrderItemCommand or DismissUnresolvedScanCommand => true,
                   _ => false
               };
    }

    /// <summary>
    /// Checks the editable values of a series
    /// </summary>
    /// <param name="command">Command carrying the values</param>
    /// <returns><see langword="true"/> if the values are valid</returns>
    private static bool AreSeriesValuesValid(SeriesDataCommand command)
    {
        return Enum.IsDefined(command.Type)
               && IsRequiredTextValid(command.TitleRomaji, SeriesLimits.TitleLength)
               && IsOptionalTextValid(command.TitleEnglish, SeriesLimits.TitleLength)
               && IsOptionalTextValid(command.TitleNative, SeriesLimits.TitleLength)
               && command.AniListVolumeCount is null or >= 0
               && (command.PublicationStatus == null || Enum.IsDefined(command.PublicationStatus.Value));
    }

    /// <summary>
    /// Checks the editable values of an edition
    /// </summary>
    /// <param name="command">Command carrying the values</param>
    /// <returns><see langword="true"/> if the values are valid</returns>
    private static bool AreEditionValuesValid(EditionDataCommand command)
    {
        return IsRequiredTextValid(command.Name, EditionLimits.NameLength)
               && Enum.IsDefined(command.Language)
               && IsOptionalTextValid(command.Publisher, EditionLimits.PublisherLength);
    }

    /// <summary>
    /// Checks the editable values of a volume
    /// </summary>
    /// <param name="command">Command carrying the values</param>
    /// <returns><see langword="true"/> if the values are valid</returns>
    private static bool AreVolumeValuesValid(VolumeDataCommand command)
    {
        return command.Number >= 0
               && IsOptionalTextValid(command.Label, VolumeLimits.LabelLength)
               && IsIsbnValid(command.Isbn)
               && IsPriceValid(command.ListPrice);
    }

    /// <summary>
    /// Checks the editable values of an order
    /// </summary>
    /// <param name="command">Command carrying the values</param>
    /// <returns><see langword="true"/> if the values are valid</returns>
    private static bool AreOrderValuesValid(OrderDataCommand command)
    {
        return IsRequiredTextValid(command.Shop, OrderLimits.ShopLength)
               && IsUrlValid(command.Url)
               && IsOptionalTextValid(command.OrderNumber, OrderLimits.OrderNumberLength);
    }

    /// <summary>
    /// Checks the items of a new order
    /// </summary>
    /// <param name="items">Items</param>
    /// <returns><see langword="true"/> if there is at least one item and all of them are valid and have different identifiers</returns>
    /// <remarks>
    /// The deserializer accepts null for the list and its entries, although both are declared as not nullable.
    /// </remarks>
    private static bool AreItemsValid(IReadOnlyList<CreateOrderItem?>? items)
    {
        return items is { Count: > 0 }
               && items.All(item => item != null && item.Id != Guid.Empty && item.VolumeId != Guid.Empty && IsPriceValid(item.Price))
               && items.DistinctBy(item => item?.Id).Count() == items.Count;
    }

    /// <summary>
    /// Checks a text that has to be present
    /// </summary>
    /// <param name="text">Text</param>
    /// <param name="maxLength">Maximum length</param>
    /// <returns><see langword="true"/> if the text is valid</returns>
    private static bool IsRequiredTextValid(string? text, int maxLength)
    {
        return string.IsNullOrWhiteSpace(text) == false
               && IsOptionalTextValid(text, maxLength);
    }

    /// <summary>
    /// Checks a text that can be missing
    /// </summary>
    /// <param name="text">Text</param>
    /// <param name="maxLength">Maximum length</param>
    /// <returns><see langword="true"/> if the text is missing or valid</returns>
    /// <remarks>
    /// PostgreSQL cannot store the NUL character.
    /// </remarks>
    private static bool IsOptionalTextValid(string? text, int maxLength)
    {
        return text == null
               || (text.Length <= maxLength
                   && text.Contains('\0') == false);
    }

    /// <summary>
    /// Checks an ISBN
    /// </summary>
    /// <param name="isbn">ISBN</param>
    /// <returns><see langword="true"/> if the ISBN is missing or a valid ISBN-13</returns>
    private static bool IsIsbnValid(string? isbn)
    {
        return isbn == null
               || Isbn13.IsValid(isbn);
    }

    /// <summary>
    /// Checks the point in time of a receipt
    /// </summary>
    /// <param name="receivedAt">Point in time</param>
    /// <returns><see langword="true"/> if the point in time is missing or set</returns>
    private static bool IsReceivedAtValid(DateTimeOffset? receivedAt)
    {
        return receivedAt != default(DateTimeOffset);
    }

    /// <summary>
    /// Checks the address of an order
    /// </summary>
    /// <param name="url">Address</param>
    /// <returns><see langword="true"/> if the address is missing or valid according to <see cref="OrderUrl"/></returns>
    private static bool IsUrlValid(string? url)
    {
        return url == null
               || OrderUrl.IsValid(url);
    }

    /// <summary>
    /// Checks the list price of a volume or the price of an order item
    /// </summary>
    /// <param name="price">Price</param>
    /// <returns><see langword="true"/> if the price is missing or can be stored without rounding</returns>
    private static bool IsPriceValid(decimal? price)
    {
        return price == null
               || (price.Value is >= 0 and <= VolumeLimits.MaxListPrice
                   && decimal.Round(price.Value, VolumeLimits.ListPriceScale) == price.Value);
    }

    #endregion // Methods
}