namespace Tsundoku.Server.Features.AniList.Protocol;

/// <summary>
/// Entry of a list of an account
/// </summary>
internal sealed class AniListMediaListEntry
{
    #region Properties

    /// <summary>
    /// Identifier of the medium
    /// </summary>
    public required int MediaId { get; init; }

    /// <summary>
    /// Value of the AniList enum <c>MediaListStatus</c>
    /// </summary>
    public string? Status { get; init; }

    /// <summary>
    /// Number of chapters read
    /// </summary>
    public int? Progress { get; init; }

    /// <summary>
    /// Number of volumes read
    /// </summary>
    public int? ProgressVolumes { get; init; }

    #endregion // Properties
}