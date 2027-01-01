namespace Tsundoku.Client.Features.Scan;

/// <summary>
/// Result of starting the camera, returned by the JavaScript module
/// </summary>
public sealed record BarcodeScannerStart
{
    #region Properties

    /// <summary>
    /// State after the attempt
    /// </summary>
    public required BarcodeScannerState State { get; init; }

    /// <summary>
    /// Whether the light of the camera can be switched
    /// </summary>
    public required bool HasTorch { get; init; }

    #endregion // Properties
}