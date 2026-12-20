using System.Globalization;

namespace Tsundoku.Shared.Localization;

/// <summary>
/// Cultures of the user interface
/// </summary>
public static class SupportedCultures
{
    #region Constants

    /// <summary>
    /// English, the default culture
    /// </summary>
    public const string English = "en";

    /// <summary>
    /// German
    /// </summary>
    public const string German = "de";

    /// <summary>
    /// Culture used when no supported culture is requested
    /// </summary>
    public const string Default = English;

    #endregion // Constants

    #region Properties

    /// <summary>
    /// All supported cultures, the default culture first
    /// </summary>
    public static IReadOnlyList<string> All { get; } = [English, German];

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Checks whether a culture name is exactly one of the supported cultures
    /// </summary>
    /// <param name="name">Culture name</param>
    /// <returns><see langword="true"/> if the culture is supported</returns>
    public static bool IsSupported(string? name)
    {
        return name != null && All.Contains(name, StringComparer.Ordinal);
    }

    /// <summary>
    /// Maps a culture name to the supported culture of its language
    /// </summary>
    /// <param name="name">Culture name, for example <c>de-AT</c></param>
    /// <returns>The supported culture of the language (for example <c>de</c>), or <see langword="null"/> if the language is not supported</returns>
    public static string? Match(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return null;
        }

        var language = name.Trim().Split('-', '_')[0].ToLowerInvariant();

        return IsSupported(language)
                   ? language
                   : null;
    }

    /// <summary>
    /// Maps the first culture name whose language is supported to its supported culture
    /// </summary>
    /// <param name="names">Culture names in the order of preference, for example the languages of the browser</param>
    /// <returns>The supported culture of the first supported language, or <see langword="null"/> if no language is supported</returns>
    public static string? MatchFirst(IEnumerable<string?> names)
    {
        foreach (var name in names)
        {
            var match = Match(name);

            if (match != null)
            {
                return match;
            }
        }

        return null;
    }

    /// <summary>
    /// Maps a culture name to the supported culture of its language, falling back to the default culture
    /// </summary>
    /// <param name="name">Culture name, for example <c>de-AT</c></param>
    /// <returns>The supported culture of the language, or <see cref="Default"/> if the language is not supported</returns>
    public static string Resolve(string? name)
    {
        return Match(name) ?? Default;
    }

    /// <summary>
    /// Gets the <see cref="CultureInfo"/> of a culture name, falling back to the default culture
    /// </summary>
    /// <param name="name">Culture name</param>
    /// <returns>The culture</returns>
    public static CultureInfo GetCulture(string? name)
    {
        return CultureInfo.GetCultureInfo(Resolve(name));
    }

    #endregion // Methods
}