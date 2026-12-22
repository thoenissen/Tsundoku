using System.Text.Json.Serialization;

namespace Tsundoku.Shared.Features.Sync;

/// <summary>
/// Reasons why the server rejects a command
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<SyncCommandError>))]
public enum SyncCommandError
{
    /// <summary>
    /// A value of the command is missing or not allowed
    /// </summary>
    Invalid,

    /// <summary>
    /// The entity or its parent does not exist
    /// </summary>
    NotFound,

    /// <summary>
    /// The entity or its parent is deleted
    /// </summary>
    Deleted,

    /// <summary>
    /// An entity with the identifier of the entity to create already exists, possibly as a deleted one
    /// </summary>
    AlreadyExists,

    /// <summary>
    /// Another series is linked to the same medium on AniList
    /// </summary>
    DuplicateAniListMediaId,

    /// <summary>
    /// Another volume has the same ISBN
    /// </summary>
    DuplicateIsbn,

    /// <summary>
    /// The cover image the command refers to is not stored or deleted
    /// </summary>
    CoverNotFound
}