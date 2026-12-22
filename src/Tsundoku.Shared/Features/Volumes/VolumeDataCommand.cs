using Tsundoku.Shared.Features.Sync;

namespace Tsundoku.Shared.Features.Volumes;

/// <summary>
/// Command carrying all editable values of a volume except its status
/// </summary>
public abstract record VolumeDataCommand : SyncCommand
{
    #region Properties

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

    #endregion // Properties
}