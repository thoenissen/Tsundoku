using System.Globalization;

using Microsoft.Extensions.Time.Testing;

using Tsundoku.Client.Features.Sync;
using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Client.Tests.Features.Sync;

/// <summary>
/// Tests the dates of the collection
/// </summary>
public sealed class CollectionCalendarTests
{
    #region Fields

    /// <summary>
    /// Provides a time at which the date differs between the time zones of the tests
    /// </summary>
    private readonly FakeTimeProvider _timeProvider = new(new DateTimeOffset(2026, 12, 24, 23, 30, 0, TimeSpan.Zero));

    /// <summary>
    /// Store holding the time zone
    /// </summary>
    private readonly CollectionStore _store = new();

    /// <summary>
    /// Calendar under test
    /// </summary>
    private readonly CollectionCalendar _calendar;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="CollectionCalendarTests"/> class
    /// </summary>
    public CollectionCalendarTests()
    {
        _calendar = new CollectionCalendar(_store, _timeProvider);
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// The current date is the one in the configured time zone, and a changed setting takes effect with the next pull
    /// </summary>
    [Fact]
    public void TodayFollowsConfiguredTimeZone()
    {
        _store.ApplyChanges(SyncTestData.CreateChangesInTimeZone("Europe/Berlin", 1), []);

        Assert.Equal(new DateOnly(2026, 12, 25), _calendar.Today);

        _store.ApplyChanges(SyncTestData.CreateChangesInTimeZone("America/New_York", 1), []);

        Assert.Equal(new DateOnly(2026, 12, 24), _calendar.Today);
    }

    /// <summary>
    /// The date of a point in time around midnight is the one in the configured time zone
    /// </summary>
    /// <param name="timeZone">Configured time zone</param>
    /// <param name="hour">Hour of December 31 in UTC</param>
    /// <param name="expected">Expected date</param>
    [Theory]
    [InlineData("Europe/Berlin", 22, "2026-12-31")]
    [InlineData("Europe/Berlin", 23, "2027-01-01")]
    [InlineData("America/New_York", 4, "2026-12-30")]
    [InlineData("America/New_York", 5, "2026-12-31")]
    public void DateFollowsConfiguredTimeZone(string timeZone, int hour, string expected)
    {
        _store.ApplyChanges(SyncTestData.CreateChangesInTimeZone(timeZone, 1), []);

        Assert.Equal(DateOnly.Parse(expected, CultureInfo.InvariantCulture), _calendar.GetDate(new DateTimeOffset(2026, 12, 31, hour, 0, 0, TimeSpan.Zero)));
    }

    /// <summary>
    /// Without a usable time zone, the current date is the one at the place of the user
    /// </summary>
    /// <param name="timeZone">Configured time zone, or <see langword="null"/> if the collection is not loaded</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Unknown/Zone")]
    public void UnknownTimeZoneIsReplacedByLocalOne(string? timeZone)
    {
        _timeProvider.SetLocalTimeZone(TimeZoneInfo.CreateCustomTimeZone("Ahead", TimeSpan.FromHours(2), "Ahead", "Ahead"));

        if (timeZone != null)
        {
            _store.ApplyChanges(SyncTestData.CreateChangesInTimeZone(timeZone, 1), []);
        }

        Assert.Equal(new DateOnly(2026, 12, 25), _calendar.Today);

        _timeProvider.SetLocalTimeZone(TimeZoneInfo.Utc);

        Assert.Equal(new DateOnly(2026, 12, 24), _calendar.Today);
    }

    /// <summary>
    /// The configured time zone decides whether a volume is still pre-ordered
    /// </summary>
    /// <param name="timeZone">Configured time zone</param>
    /// <param name="expected">Whether a volume released on December 25 is expected to be pre-ordered</param>
    [Theory]
    [InlineData("Europe/Berlin", false)]
    [InlineData("America/New_York", true)]
    public void PreOrderEndsInConfiguredTimeZone(string timeZone, bool expected)
    {
        var volume = SyncTestData.CreateVolume(SyncTestData.CreateEdition(SyncTestData.CreateSeries())) with
                                                                                                        {
                                                                                                            Status = VolumeStatus.Ordered,
                                                                                                            ReleaseDate = new DateOnly(2026, 12, 25)
                                                                                                        };

        _store.ApplyChanges(SyncTestData.CreateChangesInTimeZone(timeZone, 1), []);

        Assert.Equal(expected, _calendar.IsPreOrdered(volume));
    }

    #endregion // Methods
}