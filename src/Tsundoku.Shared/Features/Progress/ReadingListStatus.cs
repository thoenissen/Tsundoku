using System.Text.Json.Serialization;

namespace Tsundoku.Shared.Features.Progress;

/// <summary>
/// Status of a medium on the AniList list of a user
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<ReadingListStatus>))]
public enum ReadingListStatus
{
    /// <summary>
    /// The user is reading the medium
    /// </summary>
    Current,

    /// <summary>
    /// The user plans to read the medium
    /// </summary>
    Planning,

    /// <summary>
    /// The user has read the medium completely
    /// </summary>
    Completed,

    /// <summary>
    /// The user stopped reading before the end
    /// </summary>
    Dropped,

    /// <summary>
    /// The user has paused reading
    /// </summary>
    Paused,

    /// <summary>
    /// The user is reading the medium again
    /// </summary>
    Repeating
}