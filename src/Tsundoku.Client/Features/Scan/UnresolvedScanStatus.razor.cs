using Microsoft.AspNetCore.Components;

namespace Tsundoku.Client.Features.Scan;

/// <summary>
/// Shows the state of an unresolved scan and why its last change did not succeed, with the same texts on every page
/// </summary>
public partial class UnresolvedScanStatus
{
    #region Properties

    /// <summary>
    /// State to show, or <see langword="null"/> to show only the problem
    /// </summary>
    [Parameter]
    [EditorRequired]
    public required UnresolvedScanState? State { get; set; }

    /// <summary>
    /// Problem to show
    /// </summary>
    [Parameter]
    [EditorRequired]
    public required UnresolvedScanProblem Problem { get; set; }

    /// <summary>
    /// Whether a screen reader announces the problem
    /// </summary>
    /// <remarks>
    /// This is not needed within a region that is announced anyway.
    /// </remarks>
    [Parameter]
    public bool IsAlert { get; set; }

    /// <summary>
    /// Whether the user has to act to keep the scan or the assignment
    /// </summary>
    private bool IsWarning => State is UnresolvedScanState.NotSent or UnresolvedScanState.NotStored or UnresolvedScanState.Unconfirmed;

    #endregion // Properties
}