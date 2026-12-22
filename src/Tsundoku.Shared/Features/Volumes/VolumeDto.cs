using Tsundoku.Shared.Features.Sync;

namespace Tsundoku.Shared.Features.Volumes;

/// <summary>
/// Volume of an edition with its individual status in the shared collection
/// </summary>
public sealed record VolumeDto : SyncEntityDto
{
    #region Properties

    /// <summary>
    /// Identifier of the edition the volume belongs to
    /// </summary>
    public required Guid EditionId { get; init; }

    /// <summary>
    /// Number of the volume, which can be fractional (for example <c>2.5</c>)
    /// </summary>
    public required decimal Number { get; init; }

    /// <summary>
    /// Text displayed instead of <see cref="Number"/>, or <see langword="null"/> to display the number
    /// </summary>
    public string? Label { get; init; }

    /// <summary>
    /// ISBN-13 without separators, or <see langword="null"/> if it is unknown
    /// </summary>
    public string? Isbn { get; init; }

    /// <summary>
    /// Release date, or <see langword="null"/> if it is unknown
    /// </summary>
    public DateOnly? ReleaseDate { get; init; }

    /// <summary>
    /// List price, or <see langword="null"/> if it is unknown
    /// </summary>
    public decimal? ListPrice { get; init; }

    /// <summary>
    /// Identifier of the cover image, or <see langword="null"/> if the volume has no cover
    /// </summary>
    public Guid? CoverImageId { get; init; }

    /// <summary>
    /// Status of the volume in the collection
    /// </summary>
    public required VolumeStatus Status { get; init; }

    /// <summary>
    /// Point in time at which the volume was received, or <see langword="null"/> if it is not received or the time is unknown
    /// </summary>
    public DateTimeOffset? ReceivedAt { get; init; }

    #endregion // Properties
}