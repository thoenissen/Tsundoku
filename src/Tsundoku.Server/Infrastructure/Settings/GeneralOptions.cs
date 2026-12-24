namespace Tsundoku.Server.Infrastructure.Settings;

/// <summary>
/// General settings of the application
/// </summary>
public sealed class GeneralOptions
{
    #region Constants

    /// <summary>
    /// Configuration section of the options
    /// </summary>
    public const string SectionName = "General";

    /// <summary>
    /// Time zone used when no time zone is configured
    /// </summary>
    public const string DefaultTimeZone = "Europe/Berlin";

    #endregion // Constants

    #region Properties

    /// <summary>
    /// Public base URL of the application, for example <c>https://app.example.com</c>
    /// </summary>
    public string? PublicBaseUrl { get; set; }

    /// <summary>
    /// IANA identifier of the time zone used for schedules and for the current date of the collection, which decides from which day on an ordered volume is no longer pre-ordered
    /// </summary>
    public string TimeZone { get; set; } = DefaultTimeZone;

    #endregion // Properties
}