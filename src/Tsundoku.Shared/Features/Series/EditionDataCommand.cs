using Tsundoku.Shared.Features.Sync;

namespace Tsundoku.Shared.Features.Series;

/// <summary>
/// Command carrying all editable values of an edition
/// </summary>
public abstract record EditionDataCommand : SyncCommand
{
    #region Properties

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