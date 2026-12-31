using Tsundoku.Client.Features.Progress;
using Tsundoku.Client.Features.Sync;
using Tsundoku.Client.Tests.Features.Sync;
using Tsundoku.Shared.Features.Account;
using Tsundoku.Shared.Features.Progress;
using Tsundoku.Shared.Features.Series;
using Tsundoku.Shared.Features.Sync;
using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Client.Tests.Features.Progress;

/// <summary>
/// Tests how the read states of all users are collected
/// </summary>
public sealed class VolumeReadStatesTests
{
    #region Fields

    /// <summary>
    /// Series of the volumes
    /// </summary>
    private readonly SeriesDto _series = SyncTestData.CreateSeries();

    /// <summary>
    /// Volume with the number 2
    /// </summary>
    private readonly VolumeDto _volume;

    /// <summary>
    /// Volume with the same number of another edition
    /// </summary>
    private readonly VolumeDto _otherEditionVolume;

    /// <summary>
    /// User created first
    /// </summary>
    private readonly UserDto _alice = SyncTestData.CreateUser("Alice", 1);

    /// <summary>
    /// User created second
    /// </summary>
    private readonly UserDto _bob = SyncTestData.CreateUser("Bob", 2);

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="VolumeReadStatesTests"/> class
    /// </summary>
    public VolumeReadStatesTests()
    {
        _volume = SyncTestData.CreateVolume(SyncTestData.CreateEdition(_series), 2);
        _otherEditionVolume = SyncTestData.CreateVolume(SyncTestData.CreateEdition(_series), 2);
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// Every user has an own state that depends on the own progress, in the order in which the users were created
    /// </summary>
    [Fact]
    public void UsersHaveOwnStates()
    {
        var states = CreateStates(_bob, _alice, CreateProgress(_bob, 1), CreateProgress(_alice, 2));

        Assert.Equal([(_alice, ReadState.Read), (_bob, ReadState.CurrentlyReading)], GetStates(states, _volume));
        Assert.Equal(GetStates(states, _volume), GetStates(states, _otherEditionVolume));
    }

    /// <summary>
    /// The progress of another medium does not count, and a user without progress is listed as well
    /// </summary>
    [Fact]
    public void ProgressOfOtherMediumIsIgnored()
    {
        var states = CreateStates(_alice, _bob, SyncTestData.CreateReadingProgress(_alice.Id, 2));

        Assert.Equal([(_alice, ReadState.Unread), (_bob, ReadState.Unread)], GetStates(states, _volume));
    }

    /// <summary>
    /// An override only affects its user and its volume
    /// </summary>
    [Fact]
    public void OverrideAffectsOneUserAndVolume()
    {
        var states = CreateStates(_alice,
                                  _bob,
                                  CreateProgress(_alice, 2),
                                  CreateProgress(_bob, 2),
                                  SyncTestData.CreateReadOverride(_alice.Id, _volume.Id, false));

        Assert.Equal([(_alice, ReadState.Unread), (_bob, ReadState.Read)], GetStates(states, _volume));
        Assert.Equal([(_alice, ReadState.Read), (_bob, ReadState.Read)], GetStates(states, _otherEditionVolume));
    }

    /// <summary>
    /// Creates the progress of a user for the series
    /// </summary>
    /// <param name="user">User</param>
    /// <param name="progressVolumes">Number of volumes read</param>
    /// <returns>The progress</returns>
    private static ReadingProgressDto CreateProgress(UserDto user, int progressVolumes)
    {
        return SyncTestData.CreateReadingProgress(user.Id) with
                                                           {
                                                               ProgressVolumes = progressVolumes
                                                           };
    }

    /// <summary>
    /// Gets the read states of a volume in a form that can be compared
    /// </summary>
    /// <param name="states">Read states</param>
    /// <param name="volume">Volume</param>
    /// <returns>The users with their states</returns>
    private static IEnumerable<(UserDto User, ReadState State)> GetStates(VolumeReadStates states, VolumeDto volume)
    {
        return states.GetStates(volume)
                     .Select(state => (state.User, state.State));
    }

    /// <summary>
    /// Creates the read states for a collection
    /// </summary>
    /// <param name="entities">Entities of the collection</param>
    /// <returns>The read states</returns>
    private VolumeReadStates CreateStates(params SyncEntityDto[] entities)
    {
        var store = new CollectionStore();

        store.ApplyChanges(SyncTestData.CreateChanges(1, entities), []);

        return new VolumeReadStates(store, _series);
    }

    #endregion // Methods
}