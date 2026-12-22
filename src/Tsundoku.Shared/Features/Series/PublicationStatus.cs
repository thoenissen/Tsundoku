using System.Text.Json.Serialization;

namespace Tsundoku.Shared.Features.Series;

/// <summary>
/// States of the original publication of a series
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<PublicationStatus>))]
public enum PublicationStatus
{
    /// <summary>
    /// The publication has been announced but has not started
    /// </summary>
    NotYetReleased,

    /// <summary>
    /// The series is being published
    /// </summary>
    Releasing,

    /// <summary>
    /// The series is complete
    /// </summary>
    Finished,

    /// <summary>
    /// The publication is paused
    /// </summary>
    Hiatus,

    /// <summary>
    /// The publication ended before the series was complete
    /// </summary>
    Cancelled
}