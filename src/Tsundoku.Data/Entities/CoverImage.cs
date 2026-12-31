namespace Tsundoku.Data.Entities;

/// <summary>
/// Cover image of a series or a volume, or avatar of a user, stored in the database
/// </summary>
/// <remarks>
/// <see cref="Data"/> and <see cref="ContentType"/> never change after the image was stored. Browsers keep an image without asking
/// again and its identifier is used as entity tag, so another image is always a new entity with a new identifier.
/// </remarks>
public class CoverImage : EntityBase
{
    #region Properties

    /// <summary>
    /// Media type of the image (for example <c>image/jpeg</c>)
    /// </summary>
    public required string ContentType { get; set; }

    /// <summary>
    /// Content of the image file
    /// </summary>
    public required byte[] Data { get; set; }

    /// <summary>
    /// URL the image was downloaded from, or <see langword="null"/> for an uploaded image
    /// </summary>
    public string? Source { get; set; }

    #endregion // Properties
}