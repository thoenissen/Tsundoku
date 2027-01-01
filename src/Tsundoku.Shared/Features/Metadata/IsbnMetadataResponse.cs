namespace Tsundoku.Shared.Features.Metadata;

/// <summary>
/// Metadata of the volume with an ISBN, as far as the source knows them
/// </summary>
/// <remarks>
/// Series and volume number are derived from texts of the source and can be wrong, so they are a proposal the user has to confirm.
/// </remarks>
public sealed record IsbnMetadataResponse
{
    #region Properties

    /// <summary>
    /// ISBN-13 without separators
    /// </summary>
    public required string Isbn { get; init; }

    /// <summary>
    /// Source of the metadata
    /// </summary>
    /// <remarks>
    /// Only the cover can come from another source.
    /// </remarks>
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
    /// HTTPS address of the cover at its source, or <see langword="null"/> if no source has one
    /// </summary>
    /// <remarks>
    /// The cover can come from another source than <see cref="Source"/>. The browser cannot load the address, because the Content Security
    /// Policy only allows images of the application. If the value is set, <c>/api/metadata/covers/{isbn}</c> serves the cover instead.
    /// </remarks>
    public string? CoverImageUrl { get; init; }

    /// <summary>
    /// HTTPS address of a smaller cover at another source, which is used if the image of <see cref="CoverImageUrl"/> cannot be downloaded or is invalid,
    /// or <see langword="null"/> if there is none
    /// </summary>
    /// <remarks>
    /// The property is required although it can be <see langword="null"/>: a cached result without it cannot be read, therefore counts as not cached, and the
    /// next lookup finds the smaller cover.
    /// </remarks>
    public required string? FallbackCoverImageUrl { get; init; }

    #endregion // Properties
}