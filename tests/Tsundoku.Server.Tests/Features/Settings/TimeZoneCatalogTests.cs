using Tsundoku.Server.Features.Settings;

namespace Tsundoku.Server.Tests.Features.Settings;

/// <summary>
/// Tests the list of time zones that can be selected
/// </summary>
public sealed class TimeZoneCatalogTests
{
    #region Methods

    /// <summary>
    /// The list contains the IANA identifiers in ordinal order without duplicates
    /// </summary>
    [Fact]
    public void ListIsOrderedAndDistinct()
    {
        var ids = TimeZoneCatalog.GetIds("Europe/Berlin");

        Assert.Contains("Europe/Berlin", ids);
        Assert.Contains("Asia/Tokyo", ids);
        Assert.Contains("UTC", ids);
        Assert.Equal(ids.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal), ids);
    }

    /// <summary>
    /// The current time zone is always listed, so that the page can show it
    /// </summary>
    [Fact]
    public void UnlistedCurrentTimeZoneIsAdded()
    {
        const string unlisted = "Europe/Unlisted";

        Assert.DoesNotContain(unlisted, TimeZoneCatalog.GetIds("UTC"));

        var ids = TimeZoneCatalog.GetIds(unlisted);

        Assert.Contains(unlisted, ids);
        Assert.Equal(ids.Order(StringComparer.Ordinal), ids);
    }

    /// <summary>
    /// A blank current time zone is no choice
    /// </summary>
    [Fact]
    public void BlankCurrentTimeZoneIsNotAdded()
    {
        Assert.Equal(TimeZoneCatalog.GetIds("UTC"), TimeZoneCatalog.GetIds(string.Empty));
    }

    #endregion // Methods
}