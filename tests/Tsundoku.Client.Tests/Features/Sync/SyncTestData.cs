using Tsundoku.Shared.Features.Series;
using Tsundoku.Shared.Features.Sync;
using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Client.Tests.Features.Sync;

/// <summary>
/// Creates entities, commands and responses for the tests of the client data layer
/// </summary>
public static class SyncTestData
{
    #region Constants

    /// <summary>
    /// Valid ISBN
    /// </summary>
    public const string Isbn = "9783551790019";

    #endregion // Constants

    #region Methods

    /// <summary>
    /// Creates a series
    /// </summary>
    /// <param name="aniListMediaId">Identifier of the medium on AniList</param>
    /// <returns>The series</returns>
    public static SeriesDto CreateSeries(int aniListMediaId = 1)
    {
        return new SeriesDto
               {
                   Id = Guid.CreateVersion7(),
                   Version = 1,
                   AniListMediaId = aniListMediaId,
                   Type = SeriesType.Manga,
                   TitleRomaji = "Series"
               };
    }

    /// <summary>
    /// Creates an edition
    /// </summary>
    /// <param name="series">Series the edition belongs to</param>
    /// <returns>The edition</returns>
    public static EditionDto CreateEdition(SeriesDto series)
    {
        return new EditionDto
               {
                   Id = Guid.CreateVersion7(),
                   Version = 1,
                   SeriesId = series.Id,
                   Name = "Edition",
                   Language = EditionLanguage.De
               };
    }

    /// <summary>
    /// Creates a volume
    /// </summary>
    /// <param name="edition">Edition the volume belongs to</param>
    /// <param name="number">Number of the volume</param>
    /// <param name="isbn">ISBN of the volume</param>
    /// <returns>The volume</returns>
    public static VolumeDto CreateVolume(EditionDto edition, decimal number = 1, string? isbn = null)
    {
        return new VolumeDto
               {
                   Id = Guid.CreateVersion7(),
                   Version = 1,
                   EditionId = edition.Id,
                   Number = number,
                   Isbn = isbn,
                   Status = VolumeStatus.NotOwned
               };
    }

    /// <summary>
    /// Creates a response of the change feed
    /// </summary>
    /// <param name="cursor">New cursor</param>
    /// <param name="entities">Changed entities</param>
    /// <returns>The response</returns>
    public static SyncChangesResponse CreateChanges(long cursor, params SyncEntityDto[] entities)
    {
        return new SyncChangesResponse
               {
                   Series = entities.OfType<SeriesDto>().ToList(),
                   Editions = entities.OfType<EditionDto>().ToList(),
                   Volumes = entities.OfType<VolumeDto>().ToList(),
                   Cursor = cursor
               };
    }

    /// <summary>
    /// Creates a command that changes the status of a volume
    /// </summary>
    /// <param name="volume">Volume the user sees</param>
    /// <param name="status">New status</param>
    /// <returns>The command</returns>
    public static SetVolumeStatusCommand CreateStatusCommand(VolumeDto volume, VolumeStatus status)
    {
        return new SetVolumeStatusCommand
               {
                   EntityId = volume.Id,
                   BaseVersion = volume.Version,
                   Status = status
               };
    }

    /// <summary>
    /// Creates a valid command of every type with a value in every field
    /// </summary>
    /// <returns>The commands</returns>
    public static IReadOnlyList<SyncCommand> CreateCommandsOfEveryType()
    {
        return [
                   new CreateSeriesCommand
                   {
                       EntityId = Guid.CreateVersion7(),
                       BaseVersion = 0,
                       AniListMediaId = 30002,
                       CoverImageId = Guid.CreateVersion7(),
                       Type = SeriesType.LightNovel,
                       TitleRomaji = "Romaji",
                       TitleEnglish = "English",
                       TitleNative = "Native",
                       AniListVolumeCount = 12,
                       PublicationStatus = PublicationStatus.Hiatus
                   },
                   new UpdateSeriesCommand
                   {
                       EntityId = Guid.CreateVersion7(),
                       BaseVersion = 2,
                       Type = SeriesType.LightNovel,
                       TitleRomaji = "Romaji",
                       TitleEnglish = "English",
                       TitleNative = "Native",
                       AniListVolumeCount = 12,
                       PublicationStatus = PublicationStatus.Hiatus
                   },
                   new DeleteSeriesCommand
                   {
                       EntityId = Guid.CreateVersion7(),
                       BaseVersion = 3
                   },
                   new SetSeriesCoverCommand
                   {
                       EntityId = Guid.CreateVersion7(),
                       BaseVersion = 10,
                       CoverImageId = Guid.CreateVersion7()
                   },
                   new CreateEditionCommand
                   {
                       EntityId = Guid.CreateVersion7(),
                       BaseVersion = 0,
                       SeriesId = Guid.CreateVersion7(),
                       Name = "Edition",
                       Language = EditionLanguage.En,
                       Publisher = "Publisher",
                       IsSpecialEdition = true
                   },
                   new UpdateEditionCommand
                   {
                       EntityId = Guid.CreateVersion7(),
                       BaseVersion = 4,
                       Name = "Edition",
                       Language = EditionLanguage.En,
                       Publisher = "Publisher",
                       IsSpecialEdition = true
                   },
                   new DeleteEditionCommand
                   {
                       EntityId = Guid.CreateVersion7(),
                       BaseVersion = 5
                   },
                   new CreateVolumeCommand
                   {
                       EntityId = Guid.CreateVersion7(),
                       BaseVersion = 0,
                       EditionId = Guid.CreateVersion7(),
                       Number = 2.5m,
                       Label = "Label",
                       Isbn = Isbn,
                       ReleaseDate = new DateOnly(2026, 12, 15),
                       ListPrice = 12.99m
                   },
                   new UpdateVolumeCommand
                   {
                       EntityId = Guid.CreateVersion7(),
                       BaseVersion = 6,
                       Number = 2.5m,
                       Label = "Label",
                       Isbn = Isbn,
                       ReleaseDate = new DateOnly(2026, 12, 15),
                       ListPrice = 12.99m
                   },
                   new DeleteVolumeCommand
                   {
                       EntityId = Guid.CreateVersion7(),
                       BaseVersion = 7
                   },
                   new SetVolumeStatusCommand
                   {
                       EntityId = Guid.CreateVersion7(),
                       BaseVersion = 8,
                       Status = VolumeStatus.Received
                   },
                   new SetVolumeCoverCommand
                   {
                       EntityId = Guid.CreateVersion7(),
                       BaseVersion = 9,
                       CoverImageId = Guid.CreateVersion7()
                   }
               ];
    }

    #endregion // Methods
}