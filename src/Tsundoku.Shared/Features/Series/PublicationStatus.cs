namespace Tsundoku.Shared.Features.Series;

/// <summary>
/// Publication status of a series
/// </summary>
public enum PublicationStatus
{
    /// <summary>
    /// The series is being published
    /// </summary>
    Releasing,

    /// <summary>
    /// The series is completed
    /// </summary>
    Finished,

    /// <summary>
    /// The publication has not started yet
    /// </summary>
    NotYetReleased,

    /// <summary>
    /// The publication ended before the series was completed
    /// </summary>
    Cancelled,

    /// <summary>
    /// The publication is paused
    /// </summary>
    Hiatus
}