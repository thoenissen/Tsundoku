namespace Tsundoku.Server.Features.Covers;

/// <summary>
/// Reasons why an image cannot be used as cover
/// </summary>
public enum CoverImageError
{
    /// <summary>
    /// The image could not be downloaded
    /// </summary>
    DownloadFailed,

    /// <summary>
    /// The file is no image of an allowed type
    /// </summary>
    InvalidContentType,

    /// <summary>
    /// The file is larger than <see cref="CoverExtensions.MaxImageSize"/>
    /// </summary>
    TooLarge
}