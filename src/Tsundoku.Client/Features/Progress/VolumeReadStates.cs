using Tsundoku.Client.Features.Sync;
using Tsundoku.Shared.Features.Account;
using Tsundoku.Shared.Features.Progress;
using Tsundoku.Shared.Features.Series;
using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Client.Features.Progress;

/// <summary>
/// Read states of all users for the volumes of one series
/// </summary>
/// <remarks>
/// The instance is a copy of the collection at the time of its creation, so pages create it once per rendering. Every query of the store
/// reads the entities of all series, which would be too slow for every volume of a large grid.
/// </remarks>
public sealed class VolumeReadStates
{
    #region Fields

    /// <summary>
    /// Users in the order in which they are shown
    /// </summary>
    private readonly IReadOnlyList<UserDto> _users;

    /// <summary>
    /// Progress of the users for the series by the identifier of the user
    /// </summary>
    private readonly Dictionary<Guid, ReadingProgressDto> _progress;

    /// <summary>
    /// Manual read states by the identifiers of the user and the volume
    /// </summary>
    private readonly Dictionary<(Guid UserId, Guid VolumeId), VolumeReadOverrideDto> _overrides;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="VolumeReadStates"/> class
    /// </summary>
    /// <param name="store">Collection</param>
    /// <param name="series">Series of the volumes</param>
    public VolumeReadStates(CollectionStore store, SeriesDto series)
    {
        _users = store.GetUsers();
        _progress = store.GetReadingProgress()
                         .Where(progress => progress.AniListMediaId == series.AniListMediaId)
                         .ToDictionary(progress => progress.UserId);
        _overrides = store.GetVolumeReadOverrides()
                          .ToDictionary(readOverride => (readOverride.UserId, readOverride.VolumeId));
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// Gets the read states of a volume
    /// </summary>
    /// <param name="volume">Volume of the series</param>
    /// <returns>One read state per user</returns>
    public IReadOnlyList<VolumeReadState> GetStates(VolumeDto volume)
    {
        return _users.Select(user => new VolumeReadState
                                     {
                                         User = user,
                                         State = ReadStateResolver.Resolve(volume.Number,
                                                                           _progress.GetValueOrDefault(user.Id),
                                                                           _overrides.GetValueOrDefault((user.Id, volume.Id)))
                                     })
                     .ToList();
    }

    #endregion // Methods
}