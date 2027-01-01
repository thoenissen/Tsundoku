namespace Tsundoku.Server.Features.Metadata;

/// <summary>
/// Series and number contained in the title of a volume
/// </summary>
public sealed record VolumeTitle
{
    #region Properties

    /// <summary>
    /// Title of the series
    /// </summary>
    public required string SeriesTitle { get; init; }

    /// <summary>
    /// Number of the volume
    /// </summary>
    public required decimal VolumeNumber { get; init; }

    #endregion // Properties
}