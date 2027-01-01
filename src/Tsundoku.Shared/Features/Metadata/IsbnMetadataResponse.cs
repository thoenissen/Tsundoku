namespace Tsundoku.Shared.Features.Metadata;

/// <summary>
/// Metadata of the volume with an ISBN, as far as the source knows them
/// </summary>
/// <remarks>
/// Series and volume number are derived from texts of the source and can be wrong, so they are a proposal the user has to confirm.
/// </remarks>
public sealed class IsbnMetadataResponse
{
    #region Properties

    /// <summary>
    /// ISBN-13 without separators
    /// </summary>
    public required string Isbn { get; init; }

    /// <summary>
    /// Source of the metadata
    /// </summary>
    public required MetadataSource Source { get; init; }

    /// <summary>
    /// Title of the volume
    /// </summary>
    public required string Title { get; init; }

    /// <summary>
    /// Title of the series, or <see langword="null"/> if it is unknown
    /// </summary>
    public string? SeriesTitle { get; init; }

    /// <summary>
    /// Number of the volume, which can be fractional (for example <c>2.5</c>), or <see langword="null"/> if it is unknown or the ISBN belongs to several volumes
    /// </summary>
    public decimal? VolumeNumber { get; init; }

    /// <summary>
    /// Publisher, or <see langword="null"/> if it is unknown
    /// </summary>
    public string? Publisher { get; init; }

    /// <summary>
    /// Release date, or <see langword="null"/> if it is unknown
    /// </summary>
    public MetadataReleaseDate? ReleaseDate { get; init; }

    /// <summary>
    /// HTTPS address of the cover at the source, or <see langword="null"/> if the source has none
    /// </summary>
    /// <remarks>
    /// The browser cannot load the address, because the Content Security Policy only allows images of the application.
    /// </remarks>
    public string? CoverImageUrl { get; init; }

    #endregion // Properties
}