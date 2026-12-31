using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Client.Features.Sync;

/// <summary>
/// Provides the dates of the collection, which are the same for all users regardless of the time zone of their browser
/// </summary>
public sealed class CollectionCalendar
{
    #region Fields

    /// <summary>
    /// Store holding the configured time zone
    /// </summary>
    private readonly CollectionStore _store;

    /// <summary>
    /// Provides the current time
    /// </summary>
    private readonly TimeProvider _timeProvider;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="CollectionCalendar"/> class
    /// </summary>
    /// <param name="store">Store holding the configured time zone</param>
    /// <param name="timeProvider">Provides the current time</param>
    public CollectionCalendar(CollectionStore store, TimeProvider timeProvider)
    {
        _store = store;
        _timeProvider = timeProvider;
    }

    #endregion // Constructor

    #region Properties

    /// <summary>
    /// Current date in the configured time zone
    /// </summary>
    public DateOnly Today => GetDate(_timeProvider.GetUtcNow());

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Gets the date of a point in time in the configured time zone
    /// </summary>
    /// <param name="time">Point in time</param>
    /// <returns>The date</returns>
    public DateOnly GetDate(DateTimeOffset time)
    {
        return DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(time, GetTimeZone()).DateTime);
    }

    /// <summary>
    /// Checks whether a volume is ordered but not released yet
    /// </summary>
    /// <param name="volume">Volume</param>
    /// <returns><see langword="true"/> if the volume is pre-ordered</returns>
    public bool IsPreOrdered(VolumeDto volume)
    {
        return VolumePreOrder.IsPreOrdered(volume.Status, volume.ReleaseDate, Today);
    }

    /// <summary>
    /// Gets the configured time zone
    /// </summary>
    /// <returns>The time zone, or the local one if the collection is not loaded or the configured one is unknown</returns>
    /// <remarks>
    /// The server does not check whether the configured time zone exists.
    /// </remarks>
    private TimeZoneInfo GetTimeZone()
    {
        return _store.TimeZone is { } id && TimeZoneInfo.TryFindSystemTimeZoneById(id, out var timeZone)
                   ? timeZone
                   : _timeProvider.LocalTimeZone;
    }

    #endregion // Methods
}