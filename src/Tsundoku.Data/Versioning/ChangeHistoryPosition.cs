namespace Tsundoku.Data.Versioning;

/// <summary>
/// Identifies the history of changes of a database and the last change in it
/// </summary>
public sealed class ChangeHistoryPosition
{
    #region Properties

    /// <summary>
    /// Identifier of the database, which differs after a backup was restored into a new one
    /// </summary>
    public required string DatabaseId { get; init; }

    /// <summary>
    /// Last value of the change sequence
    /// </summary>
    public required long LastSequence { get; init; }

    #endregion // Properties
}