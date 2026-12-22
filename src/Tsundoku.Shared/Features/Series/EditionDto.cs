using Tsundoku.Shared.Features.Sync;

namespace Tsundoku.Shared.Features.Series;

/// <summary>
/// Edition of a series, for example the German edition
/// </summary>
public sealed record EditionDto : SyncEntityDto
{
    #region Properties

    /// <summary>
    /// Identifier of the series the edition belongs to
    /// </summary>
    public required Guid SeriesId { get; init; }

    /// <summary>
    /// Name of the edition
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// Language of the edition
    /// </summary>
    public required EditionLanguage Language { get; init; }

    /// <summary>
    /// Publisher, or <see langword="null"/> if it is unknown
    /// </summary>
    public string? Publisher { get; init; }

    /// <summary>
    /// Whether the edition is a special edition
    /// </summary>
    public bool IsSpecialEdition { get; init; }

    #endregion // Properties
}