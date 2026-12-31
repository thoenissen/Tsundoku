namespace Tsundoku.Server.Features.AniList.Protocol;

/// <summary>
/// Account the access token belongs to
/// </summary>
internal sealed class AniListViewer
{
    #region Properties

    /// <summary>
    /// Identifier of the account
    /// </summary>
    public required int Id { get; init; }

    /// <summary>
    /// Name of the account
    /// </summary>
    public string? Name { get; init; }

    /// <summary>
    /// Avatar of the account
    /// </summary>
    public AniListAvatar? Avatar { get; init; }

    #endregion // Properties
}