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

    #region Methods

    /// <summary>
    /// Gets the origin of the configured public base URL
    /// </summary>
    /// <param name="origin">Scheme, host and port of the public base URL</param>
    /// <returns><see langword="true"/> if a valid public base URL is configured</returns>
    public bool TryGetPublicOrigin(out string origin)
    {
        origin = string.Empty;

        if (Uri.TryCreate(PublicBaseUrl, UriKind.Absolute, out var uri) == false
            || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
        {
            return false;
        }

        origin = uri.GetLeftPart(UriPartial.Authority);

        return true;
    }

    #endregion // Methods
}