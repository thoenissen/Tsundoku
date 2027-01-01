namespace Tsundoku.Shared.Features.Metadata;

/// <summary>
/// Release date as far as the source knows it
/// </summary>
/// <remarks>
/// Most sources only know the year or the month. The missing parts stay empty instead of being filled with an invented day.
/// </remarks>
public sealed record MetadataReleaseDate
{
    #region Properties

    /// <summary>
    /// Year
    /// </summary>
    public required int Year { get; init; }

    /// <summary>
    /// Month from 1 to 12, or <see langword="null"/> if it is unknown
    /// </summary>
    public int? Month { get; init; }

    /// <summary>
    /// Day of the month, or <see langword="null"/> if it is unknown; only set together with <see cref="Month"/>
    /// </summary>
    public int? Day { get; init; }

    #endregion // Properties
}