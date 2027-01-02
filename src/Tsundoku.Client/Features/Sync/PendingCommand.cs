using Tsundoku.Client.Features.Covers;
using Tsundoku.Shared.Features.Sync;

namespace Tsundoku.Client.Features.Sync;

/// <summary>
/// Dispatched command whose effect is not yet part of the confirmed entities
/// </summary>
/// <remarks>
/// Only the <see cref="CollectionStore"/>, the <see cref="SyncService"/> and the <see cref="CommandDispatcher"/> change it.
/// </remarks>
public sealed class PendingCommand
{
    #region Fields

    /// <summary>
    /// Completes with the result
    /// </summary>
    private readonly TaskCompletionSource<SyncCommandResult> _completion = new();

    #endregion // Fields

    #region Properties

    /// <summary>
    /// Command
    /// </summary>
    public required SyncCommand Command { get; init; }

    /// <summary>
    /// Point in time at which the command was dispatched
    /// </summary>
    public required DateTimeOffset DispatchedAt { get; init; }

    /// <summary>
    /// Image that has to be uploaded before the command is sent, or <see langword="null"/> if there is none or it is already uploaded
    /// </summary>
    public CoverUpload? Cover { get; set; }

    /// <summary>
    /// Whether the attempt to store the command on the device has ended, which is the condition for sending it
    /// </summary>
    public bool IsSaved { get; set; }

    /// <summary>
    /// Whether the command is stored on the device; <see langword="false"/> after <see cref="IsSaved"/> means that it could not be stored
    /// </summary>
    public bool IsStored { get; set; }

    /// <summary>
    /// Whether an earlier attempt to send the command or its image was not answered
    /// </summary>
    public bool IsWaiting { get; set; }

    /// <summary>
    /// Whether the <see cref="CommandDispatcher"/> still waits for the first attempt and decides who reports a refusal
    /// </summary>
    public bool IsAwaited { get; set; }

    /// <summary>
    /// Result of the command, or <see langword="null"/> until it is answered
    /// </summary>
    public SyncCommandResult? Result { get; set; }

    /// <summary>
    /// Refusal the user has to be told about, or <see langword="null"/> if there is none
    /// </summary>
    public OutboxRefusal? Refusal { get; set; }

    /// <summary>
    /// Whether the server has applied the command, so the next pull returns its effect
    /// </summary>
    public bool IsAcknowledged => Result is { Status: not SyncCommandStatus.Rejected };

    /// <summary>
    /// Completes with the result after the pull that follows the answer has ended
    /// </summary>
    public Task<SyncCommandResult> Completion => _completion.Task;

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Passes the result on to everybody waiting for it
    /// </summary>
    public void Finish()
    {
        if (Result != null)
        {
            _completion.TrySetResult(Result);
        }
    }

    #endregion // Methods
}