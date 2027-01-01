using Tsundoku.Shared.Features.Sync;
using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Client.Features.Scan;

/// <summary>
/// Receipt of a volume by a scan, which can be undone. Only the <see cref="ScanSession"/> changes it.
/// </summary>
public sealed class ScanReceipt
{
    #region Properties

    /// <summary>
    /// Volume as it was before the scan
    /// </summary>
    public required VolumeDto Volume { get; init; }

    /// <summary>
    /// Status an undo restores
    /// </summary>
    public required VolumeStatus PreviousStatus { get; init; }

    /// <summary>
    /// Whether it is certain that the scan itself has received the volume
    /// </summary>
    /// <remarks>
    /// If not, somebody else may have received the volume before, or <see cref="PreviousStatus"/> may be outdated, so the receipt must not
    /// be undone.
    /// </remarks>
    public bool IsOwn { get; set; }

    /// <summary>
    /// Commands of the last change, which are kept to send the same instances again
    /// </summary>
    public required IReadOnlyList<SyncCommand> Commands { get; set; }

    /// <summary>
    /// Whether the last change undoes the receipt
    /// </summary>
    public bool IsUndo { get; set; }

    /// <summary>
    /// Whether the last change is not answered yet
    /// </summary>
    public bool IsRunning { get; set; }

    /// <summary>
    /// Reason why the last change did not succeed, which stays until a repetition is answered
    /// </summary>
    public ScanReceiptProblem Problem { get; set; }

    #endregion // Properties
}