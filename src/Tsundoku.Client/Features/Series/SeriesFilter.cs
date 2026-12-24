using System.Globalization;

using Tsundoku.Shared.Features.Series;

namespace Tsundoku.Client.Features.Series;

/// <summary>
/// Search and filters of the overview, which are kept until the application is reloaded or closed
/// </summary>
public sealed class SeriesFilter
{
    #region Constants

    /// <summary>
    /// Differences ignored by the search, so that titles are found without typing diacritics or the exact kind of kana
    /// </summary>
    private const CompareOptions TextComparison = CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace | CompareOptions.IgnoreWidth | CompareOptions.IgnoreKanaType;

    #endregion // Constants

    #region Properties

    /// <summary>
    /// Words to find in the titles, or a blank text to find every series
    /// </summary>
    public string? Text { get; set; }

    /// <summary>
    /// Type of the series, or <see langword="null"/> for all types
    /// </summary>
    public SeriesType? Type { get; set; }

    /// <summary>
    /// Language in which the series has an edition, or <see langword="null"/> for all languages
    /// </summary>
    public EditionLanguage? Language { get; set; }

    /// <summary>
    /// Whether only series with missing volumes match; only the volumes in <see cref="Language"/> count if it is set
    /// </summary>
    public bool HasMissingVolumes { get; set; }

    /// <summary>
    /// Whether only series with open orders match; only the volumes in <see cref="Language"/> count if it is set
    /// </summary>
    public bool HasOpenOrders { get; set; }

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Checks whether a series meets all criteria
    /// </summary>
    /// <param name="entry">Entry of the series</param>
    /// <returns><see langword="true"/> if the series matches</returns>
    public bool Matches(SeriesOverviewEntry entry)
    {
        return (Type == null || entry.Series.Type == Type)
               && MatchesVolumes(entry.Languages)
               && MatchesText(entry.Series);
    }

    /// <summary>
    /// Checks whether a title contains a word
    /// </summary>
    /// <param name="title">Title, or <see langword="null"/> if it is unknown</param>
    /// <param name="word">Word</param>
    /// <returns><see langword="true"/> if the title contains the word</returns>
    private static bool Contains(string? title, string word)
    {
        return title != null && CultureInfo.InvariantCulture.CompareInfo.IndexOf(title, word, TextComparison) >= 0;
    }

    /// <summary>
    /// Checks the language, the missing volumes and the open orders
    /// </summary>
    /// <param name="languages">Volumes per language</param>
    /// <returns><see langword="true"/> if the volumes match</returns>
    /// <remarks>
    /// Without a selected language, the missing volume and the open order can belong to different languages.
    /// </remarks>
    private bool MatchesVolumes(IReadOnlyList<SeriesLanguageVolumes> languages)
    {
        var selected = languages.Where(volumes => Language == null || volumes.Language == Language)
                                .ToList();

        return (Language == null || selected.Count > 0)
               && (HasMissingVolumes == false || selected.Exists(volumes => volumes.Missing > 0))
               && (HasOpenOrders == false || selected.Exists(volumes => volumes.WithOpenOrder > 0));
    }

    /// <summary>
    /// Checks whether every word of the search occurs in at least one of the titles
    /// </summary>
    /// <param name="series">Series</param>
    /// <returns><see langword="true"/> if the titles match</returns>
    private bool MatchesText(SeriesDto series)
    {
        var words = (Text ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

        return words.All(word => Contains(series.TitleRomaji, word)
                                 || Contains(series.TitleEnglish, word)
                                 || Contains(series.TitleNative, word));
    }

    #endregion // Methods
}