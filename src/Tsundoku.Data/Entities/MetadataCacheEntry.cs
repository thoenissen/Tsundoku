namespace Tsundoku.Data.Entities;

/// <summary>
/// Cached metadata of an ISBN, so that the sources are not requested again for the same book
/// </summary>
/// <remarks>
/// The entries are not synchronized to clients, so the entity does not derive from <see cref="EntityBase"/>.
/// </remarks>
public class MetadataCacheEntry
{
    #region Properties

    /// <summary>
    /// ISBN-13 without separators
    /// </summary>
    public required string Isbn { get; set; }

    /// <summary>
    /// Metadata as JSON text, which is only read and written as a whole
    /// </summary>
    public required string Content { get; set; }

    /// <summary>
    /// Point in time from which the entry is no longer used
    /// </summary>
    public required DateTimeOffset ExpiresAt { get; set; }

    #endregion // Properties
}