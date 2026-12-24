namespace Tsundoku.Client.Features.Series;

/// <summary>
/// Reasons why the last change on the page of a series did not succeed
/// </summary>
public enum SeriesDetailProblem
{
    /// <summary>
    /// There was no change yet, or it succeeded
    /// </summary>
    None,

    /// <summary>
    /// The change contains an invalid value, so nothing was sent
    /// </summary>
    NotSaved,

    /// <summary>
    /// The server did not answer the commands, so it is unknown which of them it has applied
    /// </summary>
    Unconfirmed,

    /// <summary>
    /// The server rejected at least one of the commands
    /// </summary>
    Incomplete
}