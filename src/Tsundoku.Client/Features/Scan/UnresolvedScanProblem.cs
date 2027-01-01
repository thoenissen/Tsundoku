namespace Tsundoku.Client.Features.Scan;

/// <summary>
/// Reason why the last change of an unresolved scan did not succeed
/// </summary>
public enum UnresolvedScanProblem
{
    /// <summary>
    /// There was no change yet, or it succeeded
    /// </summary>
    None,

    /// <summary>
    /// The scan could not be dismissed
    /// </summary>
    DismissFailed,

    /// <summary>
    /// The scan could not be resolved with the volume that already has the ISBN
    /// </summary>
    ResolveFailed,

    /// <summary>
    /// The server rejected the assignment
    /// </summary>
    AssignmentRejected,

    /// <summary>
    /// The server rejected the assignment because another volume has the ISBN
    /// </summary>
    DuplicateIsbn
}