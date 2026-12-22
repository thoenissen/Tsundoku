namespace Tsundoku.Shared.Features.Sync;

/// <summary>
/// Fields every synchronized entity has on the client
/// </summary>
public abstract record SyncEntityDto
{
    #region Properties

    /// <summary>
    /// Identifier (UUID v7)
    /// </summary>
    public required Guid Id { get; init; }

    /// <summary>
    /// Version of the entity, which a command passes as <see cref="SyncCommand.BaseVersion"/>
    /// </summary>
    public required long Version { get; init; }

    /// <summary>
    /// Whether the entity is deleted (tombstone)
    /// </summary>
    public bool IsDeleted { get; init; }

    #endregion // Properties
}