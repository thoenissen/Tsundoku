using Tsundoku.Shared.Features.Series;
using Tsundoku.Shared.Features.Sync;
using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Client.Features.Sync;

/// <summary>
/// Applies commands to the entities of the client the way the server applies them
/// </summary>
/// <remarks>
/// A command the server would reject because of the state of the collection has no effect. The version of an entity only changes
/// when the entity does, so a second command issued before the first one is answered carries the right version.
/// </remarks>
public static class CommandProjection
{
    #region Methods

    /// <summary>
    /// Applies a command
    /// </summary>
    /// <param name="state">Entities to change</param>
    /// <param name="command">Command</param>
    /// <param name="dispatchedAt">Point in time at which the command was dispatched</param>
    public static void Apply(CollectionState state, SyncCommand command, DateTimeOffset dispatchedAt)
    {
        switch (command)
        {
            case CreateSeriesCommand create:
                {
                    CreateSeries(state, create);
                }
                break;

            case UpdateSeriesCommand update:
                {
                    Change(state.Series, update.EntityId, series => Update(series, update));
                }
                break;

            case DeleteSeriesCommand delete:
                {
                    DeleteSeries(state, delete.EntityId);
                }
                break;

            case SetSeriesCoverCommand cover:
                {
                    // The client cannot check whether the image is stored. If it is not, the server rejects the command, which undoes the change.
                    Change(state.Series,
                           cover.EntityId,
                           series => series with
                                            {
                                                CoverImageId = cover.CoverImageId
                                            });
                }
                break;

            case CreateEditionCommand create:
                {
                    CreateEdition(state, create);
                }
                break;

            case UpdateEditionCommand update:
                {
                    Change(state.Editions, update.EntityId, edition => Update(edition, update));
                }
                break;

            case DeleteEditionCommand delete:
                {
                    DeleteEdition(state, delete.EntityId);
                }
                break;

            default:
                {
                    ApplyToVolume(state, command, dispatchedAt);
                }
                break;
        }
    }

    /// <summary>
    /// Applies a command of a volume
    /// </summary>
    /// <param name="state">Entities to change</param>
    /// <param name="command">Command</param>
    /// <param name="dispatchedAt">Point in time at which the command was dispatched</param>
    private static void ApplyToVolume(CollectionState state, SyncCommand command, DateTimeOffset dispatchedAt)
    {
        switch (command)
        {
            case CreateVolumeCommand create:
                {
                    CreateVolume(state, create);
                }
                break;

            case UpdateVolumeCommand update:
                {
                    if (IsIsbnUsedByOtherVolume(state, update) == false)
                    {
                        Change(state.Volumes, update.EntityId, volume => Update(volume, update));
                    }
                }
                break;

            case DeleteVolumeCommand delete:
                {
                    Delete(state.Volumes, delete.EntityId);
                }
                break;

            case SetVolumeStatusCommand status:
                {
                    Change(state.Volumes, status.EntityId, volume => SetStatus(volume, status.Status, dispatchedAt));
                }
                break;

            case SetVolumeCoverCommand cover:
                {
                    // The client cannot check whether the image is stored. If it is not, the server rejects the command, which undoes the change.
                    Change(state.Volumes,
                           cover.EntityId,
                           volume => volume with
                                            {
                                                CoverImageId = cover.CoverImageId
                                            });
                }
                break;

            default:
                {
                    throw new NotSupportedException($"The command type '{command.GetType().Name}' is not supported.");
                }
        }
    }

    /// <summary>
    /// Creates a series unless it already exists or another series is linked to the same medium on AniList
    /// </summary>
    /// <param name="state">Entities to change</param>
    /// <param name="command">Command</param>
    /// <remarks>
    /// The client cannot check whether the cover is stored. If it is not, the server rejects the command, which undoes the series.
    /// </remarks>
    private static void CreateSeries(CollectionState state, CreateSeriesCommand command)
    {
        if (state.Series.Values.Any(series => series.IsDeleted == false && series.AniListMediaId == command.AniListMediaId))
        {
            return;
        }

        state.Series.TryAdd(command.EntityId,
                            new SeriesDto
                            {
                                Id = command.EntityId,
                                Version = 1,
                                AniListMediaId = command.AniListMediaId,
                                Type = command.Type,
                                TitleRomaji = command.TitleRomaji,
                                TitleEnglish = command.TitleEnglish,
                                TitleNative = command.TitleNative,
                                CoverImageId = command.CoverImageId,
                                AniListVolumeCount = command.AniListVolumeCount,
                                PublicationStatus = command.PublicationStatus
                            });
    }

    /// <summary>
    /// Creates an edition unless it already exists or its series is missing
    /// </summary>
    /// <param name="state">Entities to change</param>
    /// <param name="command">Command</param>
    private static void CreateEdition(CollectionState state, CreateEditionCommand command)
    {
        if (IsAvailable(state.Series, command.SeriesId) == false)
        {
            return;
        }

        state.Editions.TryAdd(command.EntityId,
                              new EditionDto
                              {
                                  Id = command.EntityId,
                                  Version = 1,
                                  SeriesId = command.SeriesId,
                                  Name = command.Name,
                                  Language = command.Language,
                                  Publisher = command.Publisher,
                                  IsSpecialEdition = command.IsSpecialEdition
                              });
    }

    /// <summary>
    /// Creates a volume unless it already exists, its edition is missing or its ISBN is already used
    /// </summary>
    /// <param name="state">Entities to change</param>
    /// <param name="command">Command</param>
    private static void CreateVolume(CollectionState state, CreateVolumeCommand command)
    {
        if (IsAvailable(state.Editions, command.EditionId) == false
            || IsIsbnUsedByOtherVolume(state, command))
        {
            return;
        }

        state.Volumes.TryAdd(command.EntityId,
                             new VolumeDto
                             {
                                 Id = command.EntityId,
                                 Version = 1,
                                 EditionId = command.EditionId,
                                 Number = command.Number,
                                 Label = command.Label,
                                 Isbn = command.Isbn,
                                 ReleaseDate = command.ReleaseDate,
                                 ListPrice = command.ListPrice,
                                 Status = VolumeStatus.NotOwned
                             });
    }

    /// <summary>
    /// Replaces the editable values of a series except its cover
    /// </summary>
    /// <param name="series">Series</param>
    /// <param name="command">Command</param>
    /// <returns>The changed series</returns>
    private static SeriesDto Update(SeriesDto series, UpdateSeriesCommand command)
    {
        return series with
                      {
                          Type = command.Type,
                          TitleRomaji = command.TitleRomaji,
                          TitleEnglish = command.TitleEnglish,
                          TitleNative = command.TitleNative,
                          AniListVolumeCount = command.AniListVolumeCount,
                          PublicationStatus = command.PublicationStatus
                      };
    }

    /// <summary>
    /// Replaces the editable values of an edition
    /// </summary>
    /// <param name="edition">Edition</param>
    /// <param name="command">Command</param>
    /// <returns>The changed edition</returns>
    private static EditionDto Update(EditionDto edition, UpdateEditionCommand command)
    {
        return edition with
                       {
                           Name = command.Name,
                           Language = command.Language,
                           Publisher = command.Publisher,
                           IsSpecialEdition = command.IsSpecialEdition
                       };
    }

    /// <summary>
    /// Replaces the editable values of a volume except its status
    /// </summary>
    /// <param name="volume">Volume</param>
    /// <param name="command">Command</param>
    /// <returns>The changed volume</returns>
    private static VolumeDto Update(VolumeDto volume, UpdateVolumeCommand command)
    {
        return volume with
                      {
                          Number = command.Number,
                          Label = command.Label,
                          Isbn = command.Isbn,
                          ReleaseDate = command.ReleaseDate,
                          ListPrice = command.ListPrice
                      };
    }

    /// <summary>
    /// Changes the status of a volume
    /// </summary>
    /// <param name="volume">Volume</param>
    /// <param name="status">New status</param>
    /// <param name="dispatchedAt">Point in time at which the command was dispatched</param>
    /// <returns>The changed volume</returns>
    private static VolumeDto SetStatus(VolumeDto volume, VolumeStatus status, DateTimeOffset dispatchedAt)
    {
        return volume with
                      {
                          Status = status,
                          ReceivedAt = VolumeReceipt.GetReceivedAt(volume.Status, volume.ReceivedAt, status, dispatchedAt)
                      };
    }

    /// <summary>
    /// Deletes a series with its editions and volumes
    /// </summary>
    /// <param name="state">Entities to change</param>
    /// <param name="id">Identifier of the series</param>
    private static void DeleteSeries(CollectionState state, Guid id)
    {
        if (IsAvailable(state.Series, id) == false)
        {
            return;
        }

        var editionIds = state.Editions
                              .Values
                              .Where(edition => edition.SeriesId == id)
                              .Select(edition => edition.Id)
                              .ToList();

        foreach (var editionId in editionIds)
        {
            DeleteEdition(state, editionId);
        }

        Delete(state.Series, id);
    }

    /// <summary>
    /// Deletes an edition with its volumes
    /// </summary>
    /// <param name="state">Entities to change</param>
    /// <param name="id">Identifier of the edition</param>
    private static void DeleteEdition(CollectionState state, Guid id)
    {
        if (IsAvailable(state.Editions, id) == false)
        {
            return;
        }

        var volumeIds = state.Volumes
                             .Values
                             .Where(volume => volume.EditionId == id)
                             .Select(volume => volume.Id)
                             .ToList();

        foreach (var volumeId in volumeIds)
        {
            Delete(state.Volumes, volumeId);
        }

        Delete(state.Editions, id);
    }

    /// <summary>
    /// Deletes a single entity
    /// </summary>
    /// <typeparam name="TEntity">Type of the entity</typeparam>
    /// <param name="entities">Entities by their identifier</param>
    /// <param name="id">Identifier of the entity</param>
    private static void Delete<TEntity>(Dictionary<Guid, TEntity> entities, Guid id)
        where TEntity : SyncEntityDto
    {
        Change(entities,
               id,
               entity => entity with
                                {
                                    IsDeleted = true
                                });
    }

    /// <summary>
    /// Replaces an entity and raises its version, unless it is missing, deleted or keeps its values
    /// </summary>
    /// <typeparam name="TEntity">Type of the entity</typeparam>
    /// <param name="entities">Entities by their identifier</param>
    /// <param name="id">Identifier of the entity</param>
    /// <param name="change">Creates the changed entity</param>
    private static void Change<TEntity>(Dictionary<Guid, TEntity> entities, Guid id, Func<TEntity, SyncEntityDto> change)
        where TEntity : SyncEntityDto
    {
        if (entities.TryGetValue(id, out var current) == false || current.IsDeleted)
        {
            return;
        }

        var changed = change(current);

        if (changed.Equals(current))
        {
            return;
        }

        // The copy of a record has the type of the original, although it is declared with the base type.
        entities[id] = (TEntity)(changed with
                                         {
                                             Version = current.Version + 1
                                         });
    }

    /// <summary>
    /// Checks whether an entity exists and is not deleted
    /// </summary>
    /// <typeparam name="TEntity">Type of the entity</typeparam>
    /// <param name="entities">Entities by their identifier</param>
    /// <param name="id">Identifier of the entity</param>
    /// <returns><see langword="true"/> if the entity is available</returns>
    private static bool IsAvailable<TEntity>(Dictionary<Guid, TEntity> entities, Guid id)
        where TEntity : SyncEntityDto
    {
        return entities.TryGetValue(id, out var entity)
               && entity.IsDeleted == false;
    }

    /// <summary>
    /// Checks whether another volume that is not deleted has the ISBN of a command
    /// </summary>
    /// <param name="state">Entities of the collection</param>
    /// <param name="command">Command carrying the ISBN</param>
    /// <returns><see langword="true"/> if the ISBN is already used</returns>
    private static bool IsIsbnUsedByOtherVolume(CollectionState state, VolumeDataCommand command)
    {
        return command.Isbn != null
               && state.Volumes.Values.Any(volume => volume.IsDeleted == false && volume.Isbn == command.Isbn && volume.Id != command.EntityId);
    }

    #endregion // Methods
}