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

    #endregion // Methods
}