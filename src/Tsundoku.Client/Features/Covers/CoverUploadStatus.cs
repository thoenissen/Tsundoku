namespace Tsundoku.Client.Features.Covers;

/// <summary>
/// Outcome of uploading a cover
/// </summary>
public enum CoverUploadStatus
{
    /// <summary>
    /// The cover is stored, so a command can refer to it
    /// </summary>
    Stored,

    /// <summary>
    /// The file cannot be used as cover, for example because it is no image of an allowed type or too large to be scaled down
    /// </summary>
    Refused,

    /// <summary>
    /// The server cannot be reached or returned an unexpected response, so it is unknown whether the cover is stored
    /// </summary>
    Failed
}