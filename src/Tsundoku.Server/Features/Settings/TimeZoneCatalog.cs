namespace Tsundoku.Server.Features.Settings;

/// <summary>
/// Lists the time zones that can be selected
/// </summary>
public static class TimeZoneCatalog
{
    #region Methods

    /// <summary>
    /// Gets the IANA identifiers of the time zones known to the server
    /// </summary>
    /// <param name="current">Current time zone, which is added if it is not listed, because the server also accepts aliases such as <c>Europe/Kiev</c></param>
    /// <returns>The identifiers in ordinal order</returns>
    public static IReadOnlyList<string> GetIds(string current)
    {
        var ids = TimeZoneInfo.GetSystemTimeZones()
                              .Where(timeZone => timeZone.HasIanaId)
                              .Select(timeZone => timeZone.Id);

        if (string.IsNullOrWhiteSpace(current) == false)
        {
            ids = ids.Append(current);
        }

        return ids.Distinct(StringComparer.Ordinal)
                  .Order(StringComparer.Ordinal)
                  .ToList();
    }

    #endregion // Methods
}