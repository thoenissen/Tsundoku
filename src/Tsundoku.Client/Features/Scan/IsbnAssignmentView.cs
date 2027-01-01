namespace Tsundoku.Client.Features.Scan;

/// <summary>
/// What <see cref="IsbnAssignment"/> shows
/// </summary>
public enum IsbnAssignmentView
{
    /// <summary>
    /// The assignment is running or unanswered. This has precedence, because only the answer tells whether the volume still has to be received.
    /// </summary>
    Pending,

    /// <summary>
    /// A volume already has the ISBN, so there is nothing to assign
    /// </summary>
    Assigned,

    /// <summary>
    /// The user chooses the volume
    /// </summary>
    Form
}