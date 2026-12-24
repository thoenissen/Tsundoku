using Tsundoku.Shared.Features.Series;

namespace Tsundoku.Client.Features.Series;

/// <summary>
/// Number of volumes a series has in one language, added up over all editions in this language
/// </summary>
public sealed record SeriesLanguageVolumes
{
    #region Properties

    /// <summary>
    /// Language of the editions
    /// </summary>
    public required EditionLanguage Language { get; init; }

    /// <summary>
    /// Number of received volumes
    /// </summary>
    public required int Received { get; init; }

    /// <summary>
    /// Number of volumes that are neither received nor ordered
    /// </summary>
    public required int Missing { get; init; }

    /// <summary>
    /// Number of all recorded volumes
    /// </summary>
    public required int Total { get; init; }

    /// <summary>
    /// Number of volumes with an open order item
    /// </summary>
    public required int WithOpenOrder { get; init; }

    #endregion // Properties
}