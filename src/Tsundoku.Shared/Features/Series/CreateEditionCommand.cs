namespace Tsundoku.Shared.Features.Series;

/// <summary>
/// Creates an edition of a series
/// </summary>
public sealed record CreateEditionCommand : EditionDataCommand
{
    #region Properties

    /// <summary>
    /// Identifier of the series the edition belongs to, which cannot be changed later
    /// </summary>
    public required Guid SeriesId { get; init; }

    #endregion // Properties
}