namespace Tsundoku.Client.Features.Sync;

/// <summary>
/// Reasons why a change was not saved
/// </summary>
/// <remarks>
/// The names are stored on the device, so a later version of the app has to know them as well. An unknown one is read as <see cref="NotSaved"/>.
/// </remarks>
public enum OutboxRefusalReason
{
    /// <summary>
    /// The server rejected the change for a reason the user does not need to know, or the stored change cannot be read anymore
    /// </summary>
    NotSaved,

    /// <summary>
    /// The entry or the one it belongs to was deleted
    /// </summary>
    Deleted,

    /// <summary>
    /// Another volume has the ISBN
    /// </summary>
    DuplicateIsbn,

    /// <summary>
    /// The image of a cover is too large
    /// </summary>
    CoverTooLarge,

    /// <summary>
    /// The file of a cover is no supported image
    /// </summary>
    CoverUnsupported,

    /// <summary>
    /// The server already has another image with the identifier of a cover
    /// </summary>
    CoverConflict,

    /// <summary>
    /// The file of a cover could not be read or converted on the device, so nothing was sent
    /// </summary>
    CoverUnreadable
}