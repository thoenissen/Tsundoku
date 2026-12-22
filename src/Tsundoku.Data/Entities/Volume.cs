using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Data.Entities;

/// <summary>
/// Volume of an edition with its individual status in the shared collection
/// </summary>
public class Volume : EntityBase
{
    #region Properties

    /// <summary>
    /// Identifier of the <see cref="Edition"/> the volume belongs to
    /// </summary>
    public required Guid EditionId { get; set; }

    /// <summary>
    /// Number of the volume, which can be fractional (for example <c>2.5</c>)
    /// </summary>
    public required decimal Number { get; set; }

    /// <summary>
    /// Text displayed instead of <see cref="Number"/>, or <see langword="null"/> to display the number
    /// </summary>
    public string? Label { get; set; }

    /// <summary>
    /// ISBN-13, unique among the volumes that are not deleted, or <see langword="null"/> if it is unknown
    /// </summary>
    /// <remarks>
    /// The value consists of the 13 digits without separators, because the unique index compares the text.
    /// </remarks>
    public string? Isbn { get; set; }

    /// <summary>
    /// Release date, or <see langword="null"/> if it is unknown
    /// </summary>
    public DateOnly? ReleaseDate { get; set; }

    /// <summary>
    /// List price, or <see langword="null"/> if it is unknown
    /// </summary>
    public decimal? ListPrice { get; set; }

    /// <summary>
    /// Identifier of the <see cref="CoverImage"/>, or <see langword="null"/> if the volume has no cover
    /// </summary>
    public Guid? CoverImageId { get; set; }

    /// <summary>
    /// Status of the volume in the collection
    /// </summary>
    public VolumeStatus Status { get; set; }

    /// <summary>
    /// Point in time at which the volume was received, or <see langword="null"/> if it is not received or the time is unknown
    /// </summary>
    public DateTimeOffset? ReceivedAt { get; set; }

    #endregion // Properties
}