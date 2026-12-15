namespace Tsundoku.Shared.Features.Setup;

/// <summary>
/// Response of a rejected setup request
/// </summary>
public sealed class SetupErrorResponse
{
    #region Properties

    /// <summary>
    /// Reason of the rejection
    /// </summary>
    public required SetupError Error { get; init; }

    #endregion // Properties
}