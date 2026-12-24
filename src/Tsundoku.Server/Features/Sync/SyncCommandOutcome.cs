using Tsundoku.Data.Entities;
using Tsundoku.Shared.Features.Sync;

namespace Tsundoku.Server.Features.Sync;

/// <summary>
/// Outcome of executing a command, including what is logged about it
/// </summary>
public sealed class SyncCommandOutcome
{
    #region Properties

    /// <summary>
    /// Outcome reported to the client
    /// </summary>
    public required SyncCommandStatus Status { get; init; }

    /// <summary>
    /// Reason of the rejection, or <see langword="null"/> if the command was not rejected
    /// </summary>
    public SyncCommandError? Error { get; init; }

    /// <summary>
    /// Version of the entity before the command, or of the deleted parent or volume if the command creates an entity that refers to one
    /// </summary>
    public long? CurrentVersion { get; init; }

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Creates the outcome of a command that created an entity or found nothing to change
    /// </summary>
    /// <returns>The outcome</returns>
    public static SyncCommandOutcome Applied()
    {
        return new SyncCommandOutcome
               {
                   Status = SyncCommandStatus.Applied
               };
    }

    /// <summary>
    /// Creates the outcome of a command that changed or deleted an entity
    /// </summary>
    /// <param name="command">Command</param>
    /// <param name="entity">Entity in its state before it is saved</param>
    /// <returns>A conflict if the command is based on another version than the current one; otherwise the regular outcome</returns>
    public static SyncCommandOutcome Changed(SyncCommand command, EntityBase entity)
    {
        return new SyncCommandOutcome
               {
                   Status = command.BaseVersion == entity.Version
                                ? SyncCommandStatus.Applied
                                : SyncCommandStatus.Conflict,
                   CurrentVersion = entity.Version
               };
    }

    /// <summary>
    /// Creates the outcome of a command that was already applied before
    /// </summary>
    /// <returns>The outcome</returns>
    public static SyncCommandOutcome Duplicate()
    {
        return new SyncCommandOutcome
               {
                   Status = SyncCommandStatus.Duplicate
               };
    }

    /// <summary>
    /// Creates the outcome of a command that cannot be applied
    /// </summary>
    /// <param name="error">Reason of the rejection</param>
    /// <returns>The outcome</returns>
    public static SyncCommandOutcome Rejected(SyncCommandError error)
    {
        return new SyncCommandOutcome
               {
                   Status = SyncCommandStatus.Rejected,
                   Error = error
               };
    }

    /// <summary>
    /// Creates the outcome of a command whose entity or parent does not exist or is deleted
    /// </summary>
    /// <param name="entity">Deleted entity, or <see langword="null"/> if it does not exist</param>
    /// <returns>The outcome</returns>
    public static SyncCommandOutcome Unavailable(EntityBase? entity)
    {
        return new SyncCommandOutcome
               {
                   Status = SyncCommandStatus.Rejected,
                   Error = entity == null
                               ? SyncCommandError.NotFound
                               : SyncCommandError.Deleted,
                   CurrentVersion = entity?.Version
               };
    }

    #endregion // Methods
}