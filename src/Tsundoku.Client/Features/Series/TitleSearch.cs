using System.Globalization;

namespace Tsundoku.Client.Features.Series;

/// <summary>
/// Searches and compares words of titles
/// </summary>
public static class TitleSearch
{
    #region Constants

    /// <summary>
    /// Differences ignored by the comparison, so that titles are found without typing diacritics or the exact kind of kana
    /// </summary>
    private const CompareOptions TextComparison = CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace | CompareOptions.IgnoreWidth | CompareOptions.IgnoreKanaType;

    #endregion // Constants

    #region Methods

    /// <summary>
    /// Checks whether every word of a search occurs in at least one of the titles
    /// </summary>
    /// <param name="search">Words to find; a blank text matches everything</param>
    /// <param name="titles">Titles, of which unknown ones are <see langword="null"/></param>
    /// <returns><see langword="true"/> if the titles match</returns>
    public static bool Matches(string? search, params IReadOnlyList<string?> titles)
    {
        var words = (search ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

        return words.All(word => titles.Any(title => Contains(title, word)));
    }

    /// <summary>
    /// Checks whether two words are equal apart from the differences the search ignores as well
    /// </summary>
    /// <param name="word">First word</param>
    /// <param name="otherWord">Second word</param>
    /// <returns><see langword="true"/> if the words are equal</returns>
    public static bool AreEqual(string word, string otherWord)
    {
        return CultureInfo.InvariantCulture.CompareInfo.Compare(word, otherWord, TextComparison) == 0;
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

    #endregion // Methods
}