using Microsoft.EntityFrameworkCore;

using Tsundoku.Data;
using Tsundoku.Server.Features.Sync;
using Tsundoku.Shared.Features.Series;
using Tsundoku.Shared.Features.Sync;

using SeriesEntity = Tsundoku.Data.Entities.Series;

namespace Tsundoku.Server.Features.Series;

/// <summary>
/// Applies the commands of series to the tracked entities
/// </summary>
/// <remarks>
/// The <see cref="SyncCommandExecutor"/> validates the commands, serializes them with every other writer and saves the changes.
/// </remarks>
public sealed class SeriesCommandHandler
{
    #region Fields

    /// <summary>
    /// Database context
    /// </summary>
    private readonly TsundokuDbContext _context;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="SeriesCommandHandler"/> class
    /// </summary>
    /// <param name="context">Database context</param>
    public SeriesCommandHandler(TsundokuDbContext context)
    {
        _context = context;
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// Creates a series
    /// </summary>
    /// <param name="command">Command</param>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns>The outcome</returns>
    public async Task<SyncCommandOutcome> CreateAsync(CreateSeriesCommand command, CancellationToken cancellationToken)
    {
        if (await _context.Series.FindIncludingDeletedAsync(command.EntityId, cancellationToken) != null)
        {
            return SyncCommandOutcome.Rejected(SyncCommandError.AlreadyExists);
        }

        if (await _context.Series.AnyAsync(series => series.AniListMediaId == command.AniListMediaId, cancellationToken))
        {
            return SyncCommandOutcome.Rejected(SyncCommandError.DuplicateAniListMediaId);
        }

        if (command.CoverImageId != null
            && await _context.CoverImages.AnyAsync(image => image.Id == command.CoverImageId, cancellationToken) == false)
        {
            return SyncCommandOutcome.Rejected(SyncCommandError.CoverNotFound);
        }

        _context.Series.Add(new SeriesEntity
                            {
                                Id = command.EntityId,
                                AniListMediaId = command.AniListMediaId,
                                Type = command.Type,
                                TitleRomaji = command.TitleRomaji,
                                TitleEnglish = command.TitleEnglish,
                                TitleNative = command.TitleNative,
                                CoverImageId = command.CoverImageId,
                                AniListVolumeCount = command.AniListVolumeCount,
                                PublicationStatus = command.PublicationStatus
                            });

        return SyncCommandOutcome.Applied();
    }

    /// <summary>
    /// Replaces the editable values of a series
    /// </summary>
    /// <param name="command">Command</param>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns>The outcome</returns>
    public async Task<SyncCommandOutcome> UpdateAsync(UpdateSeriesCommand command, CancellationToken cancellationToken)
    {
        var series = await _context.Series.FindIncludingDeletedAsync(command.EntityId, cancellationToken);

        if (series == null || series.IsDeleted)
        {
            return SyncCommandOutcome.Unavailable(series);
        }

        series.Type = command.Type;
        series.TitleRomaji = command.TitleRomaji;
        series.TitleEnglish = command.TitleEnglish;
        series.TitleNative = command.TitleNative;
        series.AniListVolumeCount = command.AniListVolumeCount;
        series.PublicationStatus = command.PublicationStatus;

        return SyncCommandOutcome.Changed(command, series);
    }

    /// <summary>
    /// Deletes a series with its editions and volumes
    /// </summary>
    /// <param name="command">Command</param>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns>The outcome</returns>
    public async Task<SyncCommandOutcome> DeleteAsync(DeleteSeriesCommand command, CancellationToken cancellationToken)
    {
        var series = await _context.Series.FindIncludingDeletedAsync(command.EntityId, cancellationToken);

        if (series == null)
        {
            return SyncCommandOutcome.Rejected(SyncCommandError.NotFound);
        }

        if (series.IsDeleted)
        {
            return SyncCommandOutcome.Applied();
        }

        var editions = await _context.Editions
                                     .Where(edition => edition.SeriesId == series.Id)
                                     .ToListAsync(cancellationToken);

        var editionIds = editions.ConvertAll(edition => edition.Id);
        var volumes = await _context.Volumes
                                    .Where(volume => editionIds.Contains(volume.EditionId))
                                    .ToListAsync(cancellationToken);

        _context.Volumes.RemoveRange(volumes);
        _context.Editions.RemoveRange(editions);
        _context.Series.Remove(series);

        return SyncCommandOutcome.Changed(command, series);
    }

    #endregion // Methods
}