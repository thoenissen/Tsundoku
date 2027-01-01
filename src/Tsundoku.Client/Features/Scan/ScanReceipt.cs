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
    /// Version of the volume that results from the receipt made by scanning
    /// </summary>
    /// <remarks>
    /// This is <see langword="null"/> if the store already showed a receipt at the scan that is not known to be the scan's own: the one of
    /// somebody else, or an own one whose answer was lost.
    /// </remarks>
    public required long? ReceivedVersion { get; init; }

    /// <summary>
    /// Point in time of the receipt made by scanning, or <see langword="null"/> if it is not known yet
    /// </summary>
    /// <remarks>
    /// It identifies the receipt after later changes of the volume. Until a pull succeeds, this is the time of the client, which the one of the server then replaces.
    /// </remarks>
    public DateTimeOffset? ReceivedAt { get; set; }

    /// <summary>
    /// Whether the answer of the server has shown that the volume was received by scanning and not by somebody else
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