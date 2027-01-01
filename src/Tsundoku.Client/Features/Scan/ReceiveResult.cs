using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Client.Features.Scan;

/// <summary>
/// Result of the last scan or assignment in the mode <see cref="ScanMode.Receive"/>
/// </summary>
public sealed class ReceiveResult
{
    #region Properties

    /// <summary>
    /// Scanned ISBN
    /// </summary>
    public required string Isbn { get; init; }

    /// <summary>
    /// Outcome at the time of the scan
    /// </summary>
    public required ReceiveOutcome Outcome { get; init; }

    /// <summary>
    /// Volume at the time of the scan, or <see langword="null"/> if no volume has the ISBN
    /// </summary>
    public VolumeDto? Volume { get; init; }

    /// <summary>
    /// Whether the ISBN was assigned to the volume right before, which the outcome <see cref="ReceiveOutcome.AlreadyReceived"/> does not tell
    /// </summary>
    public bool IsAssigned { get; init; }

    /// <summary>
    /// Whether the volume was created or has got its ISBN without the cover of the lookup it should get
    /// </summary>
    public bool IsCoverMissing { get; init; }

    /// <summary>
    /// Receipt the outcome depends on, or <see langword="null"/> if there is none
    /// </summary>
    /// <remarks>
    /// If the receipt has a problem, <see cref="Outcome"/> is not true.
    /// </remarks>
    public ScanReceipt? Receipt { get; init; }

    #endregion // Properties
}