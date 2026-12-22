namespace Tsundoku.Client.Features.Series;

/// <summary>
/// Reasons why the last attempt to create a series did not succeed
/// </summary>
public enum AddSeriesProblem
{
    /// <summary>
    /// There was no attempt yet, or it succeeded
    /// </summary>
    None,

    /// <summary>
    /// The server did not answer the request to store the cover, so no command was sent
    /// </summary>
    ConnectionFailed,

    /// <summary>
    /// The server could not store the cover, so no command was sent
    /// </summary>
    CoverUnavailable,

    /// <summary>
    /// The server did not answer the commands, so it is unknown which of them it has applied
    /// </summary>
    Unconfirmed,

    /// <summary>
    /// The series is not part of the collection
    /// </summary>
    NotCreated,

    /// <summary>
    /// The series was created, but the edition or some of the volumes were rejected
    /// </summary>
    PartlyCreated,

    /// <summary>
    /// The series is already part of the collection, but the client has not received it yet
    /// </summary>
    AlreadyExists
}