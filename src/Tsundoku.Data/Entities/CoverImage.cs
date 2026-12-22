namespace Tsundoku.Data.Entities;

/// <summary>
/// Cover image of a series or a volume, stored in the database
/// </summary>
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