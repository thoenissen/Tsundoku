using Tsundoku.Shared.Features.Series;

namespace Tsundoku.Data.Entities;

/// <summary>
/// Edition of a series, for example the German edition
/// </summary>
public class Edition : EntityBase
{
    #region Properties

    /// <summary>
    /// Identifier of the <see cref="Series"/> the edition belongs to
    /// </summary>
    public required Guid SeriesId { get; set; }

    /// <summary>
    /// Name of the edition
    /// </summary>
    public required string Name { get; set; }

    /// <summary>
    /// Language of the edition
    /// </summary>
    public required EditionLanguage Language { get; set; }

    /// <summary>
    /// Publisher, or <see langword="null"/> if it is unknown
    /// </summary>
    public string? Publisher { get; set; }

    /// <summary>
    /// Whether the edition is a special edition
    /// </summary>
    public bool IsSpecialEdition { get; set; }

    #endregion // Properties
}