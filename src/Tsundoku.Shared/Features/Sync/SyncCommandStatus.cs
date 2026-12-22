using System.Text.Json.Serialization;

namespace Tsundoku.Shared.Features.Sync;

/// <summary>
/// Outcome of a command
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<SyncCommandStatus>))]
public enum SyncCommandStatus
{
    /// <summary>
    /// The command was applied
    /// </summary>
    Applied,

    /// <summary>
    /// The command had already been applied before and was not applied again
    /// </summary>
    Duplicate,

    /// <summary>
    /// The command was applied, although the entity had changed since the version the command is based on
    /// </summary>
    Conflict,

    /// <summary>
    /// The command was not applied
    /// </summary>
    Rejected
}