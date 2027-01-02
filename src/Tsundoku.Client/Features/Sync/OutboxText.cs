using System.Globalization;

using Microsoft.Extensions.Localization;

using Tsundoku.Client.Features.Volumes;
using Tsundoku.Shared.Features.Covers;
using Tsundoku.Shared.Features.Orders;
using Tsundoku.Shared.Features.Progress;
using Tsundoku.Shared.Features.Scan;
using Tsundoku.Shared.Features.Series;
using Tsundoku.Shared.Features.Sync;
using Tsundoku.Shared.Features.Volumes;
using Tsundoku.Shared.Localization;

namespace Tsundoku.Client.Features.Sync;

/// <summary>
/// Describes refused changes
/// </summary>
/// <remarks>
/// The names are also read from deleted entries, because most refusals are about them. An entry that was never created is named by the refused
/// command that should have created it. Only an existing entry has an address.
/// </remarks>
public static class OutboxText
{
    #region Methods

    /// <summary>
    /// Gets the text of a reason
    /// </summary>
    /// <param name="reason">Reason</param>
    /// <param name="localizer">Provides the localized texts</param>
    /// <returns>The text</returns>
    public static string GetReason(OutboxRefusalReason reason, IStringLocalizer<SharedResources> localizer)
    {
        return reason switch
               {
                   OutboxRefusalReason.Deleted => localizer["Outbox.Deleted"],
                   OutboxRefusalReason.DuplicateIsbn => localizer["VolumeDetail.DuplicateIsbn"],
                   OutboxRefusalReason.CoverTooLarge => localizer["Outbox.CoverTooLarge", CoverLimits.MaxImageMegabytes],
                   OutboxRefusalReason.CoverUnsupported => localizer["Outbox.CoverUnsupported"],
                   OutboxRefusalReason.CoverConflict => localizer["Outbox.CoverConflict"],
                   OutboxRefusalReason.CoverUnreadable => localizer["Outbox.CoverUnreadable"],
                   _ => localizer["SeriesDetail.NotSaved"]
               };
    }

    /// <summary>
    /// Gets the name and the address of the entry a refused change was about
    /// </summary>
    /// <param name="refusal">Refusal</param>
    /// <param name="store">Store holding the collection</param>
    /// <param name="localizer">Provides the localized texts</param>
    /// <returns>The name, and the address or <see langword="null"/> if the entry does not exist</returns>
    public static (string Title, string? Href) GetSubject(OutboxRefusal refusal, CollectionStore store, IStringLocalizer<SharedResources> localizer)
    {
        var (title, href) = refusal.Command switch
                            {
                                SeriesDataCommand or DeleteSeriesCommand => GetSeries(refusal.Command.EntityId, store),
                                SetSeriesCoverCommand cover => GetCover(GetSeries(cover.EntityId, store), localizer),
                                EditionDataCommand or DeleteEditionCommand => GetEdition(refusal.Command.EntityId, store),
                                VolumeDataCommand or DeleteVolumeCommand or SetVolumeStatusCommand or MarkVolumeReceivedCommand => GetVolume(refusal.Command.EntityId, store, localizer),
                                SetVolumeCoverCommand cover => GetCover(GetVolume(cover.EntityId, store, localizer), localizer),
                                SetVolumeReadOverrideCommand readOverride => GetVolume(readOverride.VolumeId, store, localizer),
                                OrderDataCommand or DeleteOrderCommand => GetOrder(refusal.Command.EntityId, store, localizer),
                                AddOrderItemCommand item => GetOrder(item.OrderId, store, localizer),
                                OrderItemDataCommand or CancelOrderItemCommand => GetOrder(store.FindOrderItemOrDeleted(refusal.Command.EntityId)?.OrderId, store, localizer),
                                CreateUnresolvedScanCommand scan => (localizer["Scan.Isbn", scan.Isbn], null),
                                ResolveUnresolvedScanCommand or DismissUnresolvedScanCommand => GetScan(refusal.Command.EntityId, store, localizer),
                                _ => (null, null)
                            };

        return (title ?? localizer["Outbox.UnknownSubject"], href);
    }

    /// <summary>
    /// Finds the refused command that should have created an entry
    /// </summary>
    /// <typeparam name="TCommand">Type of the command</typeparam>
    /// <param name="id">Identifier of the entry</param>
    /// <param name="store">Store holding the refusals</param>
    /// <returns>The command, or <see langword="null"/> if there is none</returns>
    private static TCommand? FindCreation<TCommand>(Guid id, CollectionStore store)
        where TCommand : SyncCommand
    {
        return store.Refusals
                    .Select(refusal => refusal.Command)
                    .OfType<TCommand>()
                    .FirstOrDefault(command => command.EntityId == id);
    }

    /// <summary>
    /// Describes the cover of an entry
    /// </summary>
    /// <param name="subject">Name and address of the entry</param>
    /// <param name="localizer">Provides the localized texts</param>
    /// <returns>The name and the address</returns>
    private static (string? Title, string? Href) GetCover((string? Title, string? Href) subject, IStringLocalizer<SharedResources> localizer)
    {
        return subject.Title == null
                   ? subject
                   : (localizer["Outbox.Cover", subject.Title], subject.Href);
    }

    /// <summary>
    /// Describes a series
    /// </summary>
    /// <param name="id">Identifier of the series</param>
    /// <param name="store">Store holding the collection</param>
    /// <returns>The name, or <see langword="null"/> if it is not known, and the address</returns>
    private static (string? Title, string? Href) GetSeries(Guid id, CollectionStore store)
    {
        return (store.FindSeriesOrDeleted(id)?.TitleRomaji ?? FindCreation<CreateSeriesCommand>(id, store)?.TitleRomaji,
                store.FindSeries(id) == null ? null : $"series/{id}");
    }

    /// <summary>
    /// Describes an edition with its series, on whose page it is shown
    /// </summary>
    /// <param name="id">Identifier of the edition</param>
    /// <param name="store">Store holding the collection</param>
    /// <returns>The name, or <see langword="null"/> if it is not known, and the address</returns>
    private static (string? Title, string? Href) GetEdition(Guid id, CollectionStore store)
    {
        var edition = store.FindEditionOrDeleted(id);
        var creation = FindCreation<CreateEditionCommand>(id, store);
        var name = edition?.Name ?? creation?.Name;

        if ((edition?.SeriesId ?? creation?.SeriesId) is not { } seriesId)
        {
            return (name, null);
        }

        var series = GetSeries(seriesId, store);

        return (series.Title == null ? name : $"{series.Title} – {name}", series.Href);
    }

    /// <summary>
    /// Describes a volume with its series
    /// </summary>
    /// <param name="id">Identifier of the volume</param>
    /// <param name="store">Store holding the collection</param>
    /// <param name="localizer">Provides the localized texts</param>
    /// <returns>The name, or <see langword="null"/> if it is not known, and the address</returns>
    private static (string? Title, string? Href) GetVolume(Guid id, CollectionStore store, IStringLocalizer<SharedResources> localizer)
    {
        var volume = store.FindVolumeOrDeleted(id);
        var creation = FindCreation<CreateVolumeCommand>(id, store);

        if ((volume?.EditionId ?? creation?.EditionId) is not { } editionId)
        {
            return (null, null);
        }

        var label = volume == null
                        ? creation?.Label
                        : volume.Label;
        var number = volume?.Number ?? creation?.Number ?? 0;
        var title = string.IsNullOrWhiteSpace(label)
                        ? localizer["VolumeDetail.Title", VolumeText.FormatNumber(number, CultureInfo.CurrentCulture)].Value
                        : label;
        var seriesId = store.FindEditionOrDeleted(editionId)?.SeriesId ?? FindCreation<CreateEditionCommand>(editionId, store)?.SeriesId;
        var seriesTitle = seriesId == null
                              ? null
                              : GetSeries(seriesId.Value, store).Title;

        return (seriesTitle == null ? title : $"{seriesTitle} – {title}",
                store.FindVolume(id) == null ? null : $"volumes/{id}");
    }

    /// <summary>
    /// Describes an order by its shop
    /// </summary>
    /// <param name="id">Identifier of the order, or <see langword="null"/> if it is not known</param>
    /// <param name="store">Store holding the collection</param>
    /// <param name="localizer">Provides the localized texts</param>
    /// <returns>The name, or <see langword="null"/> if it is not known, and the address</returns>
    private static (string? Title, string? Href) GetOrder(Guid? id, CollectionStore store, IStringLocalizer<SharedResources> localizer)
    {
        if (id is not { } orderId
            || (store.FindOrderOrDeleted(orderId)?.Shop ?? FindCreation<CreateOrderCommand>(orderId, store)?.Shop) is not { } shop)
        {
            return (null, null);
        }

        return (localizer["Outbox.Order", shop],
                store.FindOrder(orderId) == null ? null : $"orders/{orderId}");
    }

    /// <summary>
    /// Describes a scan by its ISBN
    /// </summary>
    /// <param name="id">Identifier of the scan</param>
    /// <param name="store">Store holding the collection</param>
    /// <param name="localizer">Provides the localized texts</param>
    /// <returns>The name, or <see langword="null"/> if it is not known; a scan has no address</returns>
    private static (string? Title, string? Href) GetScan(Guid id, CollectionStore store, IStringLocalizer<SharedResources> localizer)
    {
        var isbn = store.FindUnresolvedScanOrDeleted(id)?.Isbn ?? FindCreation<CreateUnresolvedScanCommand>(id, store)?.Isbn;

        return (isbn == null ? null : localizer["Scan.Isbn", isbn].Value, null);
    }

    #endregion // Methods
}