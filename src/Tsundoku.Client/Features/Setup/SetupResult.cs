using Tsundoku.Shared.Features.Setup;

namespace Tsundoku.Client.Features.Setup;

/// <summary>
/// Result of a setup request
/// </summary>
public sealed class SetupResult
{
    #region Properties

    /// <summary>
    /// Whether the request succeeded
    /// </summary>
    public required bool Succeeded { get; init; }

    /// <summary>
    /// Reason of the rejection, or <see langword="null"/> if the request succeeded or the server could not be reached
    /// </summary>
    public SetupError? Error { get; init; }

    #endregion // Properties
}