using System.Text;

using Tsundoku.Client.Features.Series;
using Tsundoku.Client.Features.Sync;
using Tsundoku.Shared.Features.Metadata;
using Tsundoku.Shared.Features.Series;

namespace Tsundoku.Client.Features.Scan;

/// <summary>
/// Proposes the series, the edition and the volume an ISBN belongs to
/// </summary>
/// <remarks>
/// Only what is unambiguous is preselected; everything else is listed, and the user chooses. One tap assigns the ISBN and receives the
/// volume, so an arbitrary preselection would put the ISBN on a wrong volume.
/// </remarks>
public static class VolumeProposals
{
    #region Constants

    /// <summary>
    /// Minimum length of a word that makes two titles similar
    /// </summary>
    private const int MinSharedWordLength = 4;

    #endregion // Constants

    #region Methods

    /// <summary>
    /// Gets the editions of all series whose titles match the result of a lookup
    /// </summary>
    /// <param name="store">Store holding the collection</param>
    /// <param name="metadata">Result of the lookup</param>
    /// <returns>The editions, starting with the ones of the series that matches best</returns>
    /// <remarks>
    /// Similar titles are included because the DNB has German titles and the collection does not: "Frieren – Nach dem Ende der Reise" is
    /// the series "Sousou no Frieren".
    /// </remarks>
    public static IReadOnlyList<EditionCandidate> FindCandidates(CollectionStore store, IsbnMetadataResponse metadata)
    {
        return CreateCandidates(store, RankSeries(store, metadata).Select(entry => entry.Series));
    }

    /// <summary>
    /// Gets the editions of all series that match a search
    /// </summary>
    /// <param name="store">Store holding the collection</param>
    /// <param name="search">Entered words</param>
    /// <returns>The editions ordered by the title of their series</returns>
    public static IReadOnlyList<EditionCandidate> Search(CollectionStore store, string search)
    {
        return CreateCandidates(store,
                                store.GetSeries()
                                     .Where(series => TitleSearch.Matches(search, series.TitleRomaji, series.TitleEnglish, series.TitleNative))
                                     .OrderBy(series => series.TitleRomaji, StringComparer.CurrentCultureIgnoreCase)
                                     .ThenBy(series => series.Id));
    }

    /// <summary>
    /// Finds the edition to preselect
    /// </summary>
    /// <param name="store">Store holding the collection</param>
    /// <param name="isbn">ISBN, whose group tells the language</param>
    /// <param name="metadata">Result of the lookup</param>
    /// <returns>The edition, or <see langword="null"/> if none or more than one fits</returns>
    /// <remarks>
    /// Only a single series with an equal title counts. A manga and the light novel it is based on often have the same title, and the
    /// lookup does not know the type. An edition of another publisher is never preselected, because it can belong to the other one of them.
    /// </remarks>
    public static EditionDto? FindEdition(CollectionStore store, string isbn, IsbnMetadataResponse metadata)
    {
        var equalSeries = RankSeries(store, metadata).Where(entry => entry.Match == SeriesMatch.Equal)
                                                     .Select(entry => entry.Series)
                                                     .Take(2)
                                                     .ToList();

        if (equalSeries.Count != 1 || GetLanguage(isbn) is not { } language)
        {
            return null;
        }

        var editions = store.GetEditions(equalSeries[0].Id)
                            .Where(edition => edition.Language == language)
                            .ToList();
        var publisherWords = GetWords(metadata.Publisher);

        if (publisherWords.Count > 0)
        {
            var ofPublisher = editions.FindAll(edition => IsContained(publisherWords, GetWords(edition.Publisher)));

            editions = ofPublisher.Count > 0
                           ? ofPublisher
                           : editions.FindAll(edition => GetWords(edition.Publisher).Count == 0);
        }

        var regular = editions.FindAll(edition => edition.IsSpecialEdition == false);

        if (regular.Count > 0)
        {
            editions = regular;
        }

        return editions.Count == 1
                   ? editions[0]
                   : null;
    }

    /// <summary>
    /// Proposes the volume of an edition with a number
    /// </summary>
    /// <param name="store">Store holding the collection</param>
    /// <param name="editionId">Identifier of the edition</param>
    /// <param name="number">Number found by the lookup, or <see langword="null"/> if it is unknown</param>
    /// <returns>The proposal, which is empty if the number is unknown, several volumes have it, or its volume has another ISBN</returns>
    public static VolumeProposal FindVolume(CollectionStore store, Guid editionId, decimal? number)
    {
        if (number == null)
        {
            return new VolumeProposal();
        }

        var volumes = store.GetVolumes(editionId)
                           .Where(volume => volume.Number == number)
                           .ToList();

        return new VolumeProposal
               {
                   VolumeId = volumes.Count == 1 && volumes[0].Isbn == null
                                  ? volumes[0].Id
                                  : null,
                   IsNewVolume = volumes.Count == 0,
                   HasOtherIsbn = volumes.Exists(volume => volume.Isbn != null)
               };
    }

    /// <summary>
    /// Gets the language of the editions whose ISBNs belong to a group
    /// </summary>
    /// <param name="isbn">ISBN</param>
    /// <returns>The language, or <see langword="null"/> for a group of another language, which no edition has</returns>
    private static EditionLanguage? GetLanguage(string isbn)
    {
        return isbn switch
               {
                   ['9', '7', '8', '3', ..] => EditionLanguage.De,
                   ['9', '7', '8', '0' or '1', ..] or ['9', '7', '9', '8', ..] => EditionLanguage.En,
                   _ => null
               };
    }

    /// <summary>
    /// Creates the candidates of all editions of several series
    /// </summary>
    /// <param name="store">Store holding the collection</param>
    /// <param name="series">Series in their order</param>
    /// <returns>The candidates</returns>
    /// <remarks>
    /// Every list query of the store reads all entities of its type, so the editions are read once and grouped here.
    /// </remarks>
    private static IReadOnlyList<EditionCandidate> CreateCandidates(CollectionStore store, IEnumerable<SeriesDto> series)
    {
        var editions = store.GetEditions()
                            .OrderBy(edition => edition.Id)
                            .ToLookup(edition => edition.SeriesId);

        return series.SelectMany(entry => editions[entry.Id].Select(edition => new EditionCandidate
                                                                               {
                                                                                   Series = entry,
                                                                                   Edition = edition
                                                                               }))
                     .ToList();
    }

    /// <summary>
    /// Compares the titles of all series with the result of a lookup
    /// </summary>
    /// <param name="store">Store holding the collection</param>
    /// <param name="metadata">Result of the lookup</param>
    /// <returns>The matching series, starting with the best match and then with the most shared words</returns>
    private static IEnumerable<(SeriesDto Series, SeriesMatch Match)> RankSeries(CollectionStore store, IsbnMetadataResponse metadata)
    {
        var words = GetWords(string.IsNullOrWhiteSpace(metadata.SeriesTitle)
                                 ? metadata.Title
                                 : metadata.SeriesTitle);

        return store.GetSeries()
                    .Select(series => CompareTitles(series, words))
                    .Where(entry => entry.Match != SeriesMatch.None)
                    .OrderBy(entry => entry.Match)
                    .ThenByDescending(entry => entry.SharedWordCount)
                    .ThenBy(entry => entry.Series.TitleRomaji, StringComparer.CurrentCultureIgnoreCase)
                    .ThenBy(entry => entry.Series.Id)
                    .Select(entry => (entry.Series, entry.Match));
    }

    /// <summary>
    /// Compares all titles of a series with the title found by the lookup
    /// </summary>
    /// <param name="series">Series</param>
    /// <param name="words">Words of the title found by the lookup</param>
    /// <returns>The series with the match of its best title and the number of different words this title shares</returns>
    private static (SeriesDto Series, SeriesMatch Match, int SharedWordCount) CompareTitles(SeriesDto series, IReadOnlyList<string> words)
    {
        string?[] titles = [series.TitleRomaji, series.TitleEnglish, series.TitleNative];

        var best = titles.Select(title => Compare(words, GetWords(title)))
                         .OrderBy(entry => entry.Match)
                         .ThenByDescending(entry => entry.SharedWordCount)
                         .First();

        return (series, best.Match, best.SharedWordCount);
    }

    /// <summary>
    /// Compares two titles
    /// </summary>
    /// <param name="words">Words of the title found by the lookup</param>
    /// <param name="otherWords">Words of a title of the series</param>
    /// <returns>The match and the number of different words both titles have</returns>
    private static (SeriesMatch Match, int SharedWordCount) Compare(IReadOnlyList<string> words, IReadOnlyList<string> otherWords)
    {
        var sharedWords = new List<string>();

        foreach (var word in words.Where(word => Contains(otherWords, word)))
        {
            if (Contains(sharedWords, word) == false)
            {
                sharedWords.Add(word);
            }
        }

        var match = SeriesMatch.None;

        if (words.Count > 0
            && words.Count == otherWords.Count
            && words.Zip(otherWords).All(pair => TitleSearch.AreEqual(pair.First, pair.Second)))
        {
            match = SeriesMatch.Equal;
        }
        else if (IsContained(words, otherWords))
        {
            match = SeriesMatch.Contained;
        }
        else if (sharedWords.Exists(word => word.Length >= MinSharedWordLength))
        {
            match = SeriesMatch.SharedWord;
        }

        return (match, sharedWords.Count);
    }

    /// <summary>
    /// Checks whether one of two texts contains all words of the other
    /// </summary>
    /// <param name="words">Words of the first text</param>
    /// <param name="otherWords">Words of the second text</param>
    /// <returns><see langword="true"/> if one text contains the other; <see langword="false"/> if one of them has no words</returns>
    private static bool IsContained(IReadOnlyList<string> words, IReadOnlyList<string> otherWords)
    {
        return words.Count > 0
               && otherWords.Count > 0
               && (words.All(word => Contains(otherWords, word))
                   || otherWords.All(word => Contains(words, word)));
    }

    /// <summary>
    /// Checks whether a text contains a word
    /// </summary>
    /// <param name="words">Words of the text</param>
    /// <param name="word">Word</param>
    /// <returns><see langword="true"/> if the text contains the word</returns>
    private static bool Contains(IReadOnlyList<string> words, string word)
    {
        return words.Any(entry => TitleSearch.AreEqual(entry, word));
    }

    /// <summary>
    /// Splits a text into its words, which consist of letters and digits
    /// </summary>
    /// <param name="text">Text, or <see langword="null"/> if it is unknown</param>
    /// <returns>The words in their order</returns>
    private static IReadOnlyList<string> GetWords(string? text)
    {
        // A diacritic can follow its letter as a character of its own, which would split the word.
        var composed = (text ?? string.Empty).Normalize(NormalizationForm.FormC);
        var separated = string.Concat(composed.Select(character => char.IsLetterOrDigit(character) ? character : ' '));

        return separated.Split(' ', StringSplitOptions.RemoveEmptyEntries);
    }

    #endregion // Methods
}