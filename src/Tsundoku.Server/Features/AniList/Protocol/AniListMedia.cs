namespace Tsundoku.Server.Features.AniList.Protocol;

/// <summary>
/// Media as described by AniList
/// </summary>
internal sealed class AniListMedia
{
    #region Properties

    /// <summary>
    /// Identifier
    /// </summary>
    public required int Id { get; init; }

    /// <summary>
    /// Titles
    /// </summary>
    public AniListMediaTitle? Title { get; init; }

    /// <summary>
    /// Value of the AniList enum <c>MediaFormat</c>
    /// </summary>
    public string? Format { get; init; }

    /// <summary>
    /// Value of the AniList enum <c>MediaStatus</c>
    /// </summary>
    public string? Status { get; init; }

    /// <summary>
    /// Number of volumes
    /// </summary>
    public int? Volumes { get; init; }

    /// <summary>
    /// Cover image
    /// </summary>
    public AniListCoverImage? CoverImage { get; init; }

    #endregion // Properties
}