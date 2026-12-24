namespace Tsundoku.Client.Features.Volumes;

/// <summary>
/// Reasons why the last change on the page of a volume did not succeed
/// </summary>
public enum VolumeDetailProblem
{
    /// <summary>
    /// There was no change yet, or it succeeded
    /// </summary>
    None,

    /// <summary>
    /// The change contains an invalid value, so nothing was sent, or the server rejected it
    /// </summary>
    NotSaved,

    /// <summary>
    /// The server did not answer the command, so it is unknown whether it has applied it
    /// </summary>
    Unconfirmed,

    /// <summary>
    /// The server rejected the change because another volume has the ISBN
    /// </summary>
    DuplicateIsbn,

    /// <summary>
    /// The chosen file cannot be used as cover
    /// </summary>
    CoverRefused,

    /// <summary>
    /// The chosen cover could not be uploaded, so the volume keeps the one it has
    /// </summary>
    CoverNotUploaded
}