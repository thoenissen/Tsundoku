using Tsundoku.Shared.Features.Metadata;

namespace Tsundoku.Server.Features.Metadata.Dnb;

/// <summary>
/// Maps the records the DNB returns for an ISBN to the metadata of one volume
/// </summary>
internal static class DnbRecordMapper
{
    #region Fields

    /// <summary>
    /// Fields naming a series, in the order they are read, with the subfield of its title
    /// </summary>
    private static readonly (string Tag, string TitleCode)[] _seriesFields = [("490", "a"), ("800", "t"), ("830", "a")];

    #endregion // Fields

    #region Methods

    /// <summary>
    /// Maps the records to the metadata
    /// </summary>
    /// <param name="isbn">Requested ISBN-13 without separators</param>
    /// <param name="records">Records in the order of the answer</param>
    /// <returns>The metadata, or <see langword="null"/> if no record with a title belongs to the ISBN</returns>
    /// <remarks>
    /// Of several records of one volume the earliest one is used: it is the original edition, and the others are reprints.
    /// </remarks>
    public static IsbnMetadataResponse? Map(string isbn, IEnumerable<MarcRecord> records)
    {
        var volumes = records.Where(record => HasIsbn(record, isbn))
                             .Select(record => MapRecord(isbn, record))
                             .OfType<IsbnMetadataResponse>()
                             .OrderBy(volume => volume.VolumeNumber == null)
                             .ThenBy(volume => volume.ReleaseDate?.Year ?? int.MaxValue)
                             .ToList();

        var numbers = volumes.Select(volume => volume.VolumeNumber)
                             .OfType<decimal>()
                             .Distinct();

        return numbers.Count() > 1
                   ? CreateSet(volumes)
                   : volumes.FirstOrDefault();
    }

    /// <summary>
    /// Creates the metadata of a set, whose ISBN is contained in the records of all its volumes
    /// </summary>
    /// <param name="volumes">Volumes of the set</param>
    /// <returns>The metadata without the values that only apply to a single volume</returns>
    private static IsbnMetadataResponse CreateSet(IReadOnlyList<IsbnMetadataResponse> volumes)
    {
        var first = volumes[0];
        var series = first.SeriesTitle ?? first.Title;

        return new IsbnMetadataResponse
               {
                   Isbn = first.Isbn,
                   Source = first.Source,
                   Title = series,
                   SeriesTitle = series,
                   Publisher = volumes.All(volume => volume.Publisher == first.Publisher)
                                   ? first.Publisher
                                   : null,
                   FallbackCoverImageUrl = null
               };
    }

    /// <summary>
    /// Checks whether a record belongs to an ISBN
    /// </summary>
    /// <param name="record">Record</param>
    /// <param name="isbn">ISBN-13 without separators</param>
    /// <returns><see langword="true"/> if the record has the ISBN as a valid one; the DNB also finds records in which it is marked as wrong</returns>
    private static bool HasIsbn(MarcRecord record, string isbn)
    {
        return record.GetFields("020")
                     .Select(field => field.GetSubfield("a"))
                     .Any(value => value?.Replace("-", string.Empty, StringComparison.Ordinal)
                                        .Replace(" ", string.Empty, StringComparison.Ordinal) == isbn);
    }

    /// <summary>
    /// Maps a single record
    /// </summary>
    /// <param name="isbn">ISBN-13 without separators</param>
    /// <param name="record">Record</param>
    /// <returns>The metadata, or <see langword="null"/> if the record has no title</returns>
    private static IsbnMetadataResponse? MapRecord(string isbn, MarcRecord record)
    {
        var titleField = record.GetFields("245").FirstOrDefault();
        var title = RemoveStatement(titleField?.GetSubfield("p") ?? titleField?.GetSubfield("a"));

        if (string.IsNullOrEmpty(title))
        {
            return null;
        }

        var volume = FindVolume(record, titleField);
        var publication = record.GetFields("264").FirstOrDefault(field => field.SecondIndicator == "1")
                              ?? record.GetFields("260").FirstOrDefault();

        return new IsbnMetadataResponse
               {
                   Isbn = isbn,
                   Source = MetadataSource.Dnb,
                   Title = title,
                   SeriesTitle = volume?.SeriesTitle,
                   VolumeNumber = volume?.VolumeNumber,
                   Publisher = publication?.GetSubfield("b"),
                   ReleaseDate = FindReleaseDate(record, publication),
                   FallbackCoverImageUrl = null
               };
    }

    /// <summary>
    /// Finds series and number of a volume
    /// </summary>
    /// <param name="record">Record</param>
    /// <param name="titleField">Field with the title</param>
    /// <returns>Series and number, or <see langword="null"/> if the record contains no number; a series without one is usually a genre of the publisher</returns>
    private static VolumeTitle? FindVolume(MarcRecord record, MarcField? titleField)
    {
        foreach (var (tag, titleCode) in _seriesFields)
        {
            var volume = record.GetFields(tag)
                               .Select(field => CreateVolume(field.GetSubfield(titleCode), field.GetSubfield("v")))
                               .FirstOrDefault(candidate => candidate != null);

            if (volume != null)
            {
                return volume;
            }
        }

        var title = RemoveStatement(titleField?.GetSubfield("a"));

        return CreateVolume(title, titleField?.GetSubfield("n"))
                   ?? (title == null
                           ? null
                           : VolumeTitleParser.Parse(title, null));
    }

    /// <summary>
    /// Creates series and number from separate texts
    /// </summary>
    /// <param name="seriesTitle">Title of the series</param>
    /// <param name="designation">Designation of the volume</param>
    /// <returns>Series and number, or <see langword="null"/> if one of them is missing</returns>
    private static VolumeTitle? CreateVolume(string? seriesTitle, string? designation)
    {
        return string.IsNullOrEmpty(seriesTitle) == false && designation != null && VolumeNumberParser.Parse(designation) is { } number
                   ? new VolumeTitle
                     {
                         SeriesTitle = seriesTitle,
                         VolumeNumber = number
                     }
                   : null;
    }

    /// <summary>
    /// Finds the release date
    /// </summary>
    /// <param name="record">Record</param>
    /// <param name="publication">Field with the publication, or <see langword="null"/> if there is none</param>
    /// <returns>The date, or <see langword="null"/> if the record does not contain one</returns>
    /// <remarks>
    /// The month of an announced volume is only contained in field 263. The publication can have a year with two digits, for which field 008 has the complete one.
    /// </remarks>
    private static MetadataReleaseDate? FindReleaseDate(MarcRecord record, MarcField? publication)
    {
        var date = MetadataReleaseDateParser.Parse(publication?.GetSubfield("c"));

        if (date?.Month != null)
        {
            return date;
        }

        var announced = ParseAnnouncedMonth(record.GetFields("263").FirstOrDefault()?.GetSubfield("a"));

        if (announced?.Month != null
            && (date == null
                || date.Year == announced.Year))
        {
            return announced;
        }

        return date ?? MetadataReleaseDateParser.Parse(record.GetControlField("008") is { Length: >= 11 } control
                                                           ? control[7..11]
                                                           : null);
    }

    /// <summary>
    /// Reads the month in which a volume is announced
    /// </summary>
    /// <param name="text">Text in the form <c>YYYYMM</c></param>
    /// <returns>The month, or <see langword="null"/> if the text has another form</returns>
    private static MetadataReleaseDate? ParseAnnouncedMonth(string? text)
    {
        return text is { Length: 6 }
                   ? MetadataReleaseDateParser.Parse($"{text[..4]}-{text[4..]}")
                   : null;
    }

    /// <summary>
    /// Removes a statement of responsibility behind a title
    /// </summary>
    /// <param name="title">Title</param>
    /// <returns>The title</returns>
    private static string? RemoveStatement(string? title)
    {
        var statement = title?.IndexOf(" / ", StringComparison.Ordinal) ?? -1;

        return statement < 0
                   ? title
                   : title?[..statement].TrimEnd();
    }

    #endregion // Methods
}