namespace Tsundoku.Client.Features.Series;

/// <summary>
/// Reasons why the last change on the page of a series did not succeed
/// </summary>
public enum SeriesDetailProblem
{
    /// <summary>
    /// There was no change yet, or it succeeded
    /// </summary>
    None,

    /// <summary>
    /// The change contains an invalid value, so nothing was sent, or the server does not know the cover it refers to
    /// </summary>
    NotSaved,

    /// <summary>
    /// The server did not answer the commands, so it is unknown which of them it has applied
    /// </summary>
    Unconfirmed,

    /// <summary>
    /// The server rejected at least one of the commands
    /// </summary>
    Incomplete,

    /// <summary>
    /// The chosen file cannot be used as cover, so the previous cover is kept
    /// </summary>
    CoverRefused,

    /// <summary>
    /// The upload of the cover failed, so the previous cover is kept
    /// </summary>
    CoverNotUploaded,

    /// <summary>
    /// AniList does not provide a usable cover, so the previous cover is kept
    /// </summary>
    CoverUnavailable,

    /// <summary>
    /// The cover could not be loaded from AniList, so the previous cover is kept
    /// </summary>
    CoverNotLoaded
}