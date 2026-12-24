namespace Tsundoku.Shared.Features.Covers;

/// <summary>
/// Limits of cover images, shared by the client and the server
/// </summary>
public static class CoverLimits
{
    #region Constants

    /// <summary>
    /// Maximum size of a cover image in megabytes, which is shown to the user
    /// </summary>
    public const int MaxImageMegabytes = 5;

    /// <summary>
    /// Maximum size of a cover image in bytes
    /// </summary>
    public const int MaxImageSize = MaxImageMegabytes * 1024 * 1024;

    #endregion // Constants
}