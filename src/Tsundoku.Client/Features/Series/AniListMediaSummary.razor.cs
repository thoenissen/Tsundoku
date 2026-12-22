using Microsoft.AspNetCore.Components;

using Tsundoku.Shared.Features.AniList;

namespace Tsundoku.Client.Features.Series;

/// <summary>
/// Cover, titles and format of a search result of AniList
/// </summary>
public partial class AniListMediaSummary
{
    #region Properties

    /// <summary>
    /// Search result
    /// </summary>
    [Parameter]
    [EditorRequired]
    public required AniListMediaResponse Media { get; set; }

    /// <summary>
    /// Title under which the series is stored
    /// </summary>
    private string? MainTitle => AddSeriesCommands.GetMainTitle(Media);

    /// <summary>
    /// Titles that differ from <see cref="MainTitle"/>
    /// </summary>
    private IEnumerable<string?> OtherTitles => new[] { Media.TitleEnglish, Media.TitleNative }.Where(title => string.IsNullOrWhiteSpace(title) == false && title != MainTitle)
                                                                                               .Distinct(StringComparer.Ordinal);

    #endregion // Properties
}