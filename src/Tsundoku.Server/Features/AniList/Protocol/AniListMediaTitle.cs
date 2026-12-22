namespace Tsundoku.Server.Features.AniList.Protocol;

/// <summary>
/// Titles of a media
/// </summary>
internal sealed class AniListMediaTitle
{
    #region Properties

    /// <summary>
    /// Romanized title
    /// </summary>
    public string? Romaji { get; init; }

    /// <summary>
    /// English title
    /// </summary>
    public string? English { get; init; }

    /// <summary>
    /// Title in the original language
    /// </summary>
    public string? Native { get; init; }

    #endregion // Properties
}