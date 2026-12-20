using Tsundoku.Shared.Features.Setup;

namespace Tsundoku.Client.Features.Setup;

/// <summary>
/// Result of a setup request
/// </summary>
public sealed class SetupResult
{
    #region Properties

    /// <summary>
    /// Outcome of the request
    /// </summary>
    public required SetupResultStatus Status { get; init; }

    /// <summary>
    /// Reason of the rejection if <see cref="Status"/> is <see cref="SetupResultStatus.Rejected"/>
    /// </summary>
    public SetupError? Error { get; init; }

    /// <summary>
    /// Whether the request succeeded
    /// </summary>
    public bool Succeeded => Status == SetupResultStatus.Succeeded;

    #endregion // Properties
}