namespace Tsundoku.Server.Features.Covers;

/// <summary>
/// Results of uploading a cover
/// </summary>
public enum CoverUploadResult
{
    /// <summary>
    /// The image was stored
    /// </summary>
    Stored,

    /// <summary>
    /// The same image was already stored under the identifier, so nothing was changed
    /// </summary>
    AlreadyStored,

    /// <summary>
    /// The identifier belongs to another image or to a deleted one, so nothing was changed
    /// </summary>
    Conflict
}