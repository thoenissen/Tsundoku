namespace Tsundoku.Data.Entities;

/// <summary>
/// Scanned ISBN no volume had at the time of the scan. It is open until it is resolved or deleted.
/// </summary>
public class UnresolvedScan : EntityBase
{
    #region Properties

    /// <summary>
    /// Scanned ISBN-13 without separators
    /// </summary>
    public required string Isbn { get; set; }

    /// <summary>
    /// Point in time of the scan
    /// </summary>
    public required DateTimeOffset ScannedAt { get; set; }

    /// <summary>
    /// Identifier of the <see cref="AppUser"/> who scanned the book
    /// </summary>
    public required Guid UserId { get; set; }

    /// <summary>
    /// Identifier of the <see cref="Volume"/> the ISBN was assigned to, or <see langword="null"/> as long as the scan is unresolved
    /// </summary>
    public Guid? ResolvedVolumeId { get; set; }

    #endregion // Properties
}