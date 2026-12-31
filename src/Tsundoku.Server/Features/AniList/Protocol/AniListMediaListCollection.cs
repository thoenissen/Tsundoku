namespace Tsundoku.Server.Features.AniList.Protocol;

/// <summary>
/// Chunk of the manga list of an account
/// </summary>
internal sealed class AniListMediaListCollection
{
    #region Properties

    /// <summary>
    /// Whether there are more entries in the next chunk
    /// </summary>
    public bool? HasNextChunk { get; init; }

    /// <summary>
    /// Status lists and custom lists with their entries of this chunk
    /// </summary>
    public IReadOnlyList<AniListMediaListGroup?>? Lists { get; init; }

    #endregion // Properties
}