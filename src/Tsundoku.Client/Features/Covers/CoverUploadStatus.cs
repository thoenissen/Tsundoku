namespace Tsundoku.Client.Features.Covers;

/// <summary>
/// Outcome of uploading a cover
/// </summary>
public enum CoverUploadStatus
{
    /// <summary>
    /// The image is stored, and a command can refer to it
    /// </summary>
    Stored,

    /// <summary>
    /// The image is larger than the server accepts, so repeating the upload is useless
    /// </summary>
    TooLarge,

    /// <summary>
    /// The server does not accept the type or the content of the image, so repeating the upload is useless
    /// </summary>
    Unsupported,

    /// <summary>
    /// The identifier belongs to another image or a deleted one, so repeating the upload is useless
    /// </summary>
    Conflict,

    /// <summary>
    /// The upload failed for another reason, for example because the server cannot be reached, and can be repeated
    /// </summary>
    Failed
}