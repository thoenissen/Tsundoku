using Tsundoku.Shared.Features.Sync;

namespace Tsundoku.Client.Features.Sync;

/// <summary>
/// Dispatched commands after the first attempt to send them
/// </summary>
public sealed class CommandSubmission
{
    #region Properties

    /// <summary>
    /// One result per command, in the order of the commands, or <see langword="null"/> if at least one command still waits to be answered
    /// </summary>
    public required IReadOnlyList<SyncCommandResult>? Results { get; init; }

    /// <summary>
    /// Completes with one result per command as soon as all of them are answered and the pull after the answer has ended, successfully or not
    /// </summary>
    /// <remarks>
    /// It does not complete if the app is closed before, and not for a cover that was replaced before its upload.
    /// </remarks>
    public required Task<IReadOnlyList<SyncCommandResult>> Completion { get; init; }

    #endregion // Properties
}