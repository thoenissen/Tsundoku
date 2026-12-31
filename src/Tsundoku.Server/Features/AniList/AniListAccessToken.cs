namespace Tsundoku.Server.Features.AniList;

/// <summary>
/// Access token issued by AniList
/// </summary>
public sealed class AniListAccessToken
{
    #region Properties

    /// <summary>
    /// Value of the token, which is a secret
    /// </summary>
    public required string Value { get; init; }

    /// <summary>
    /// Time for which the token is valid
    /// </summary>
    public required TimeSpan Lifetime { get; init; }

    #endregion // Properties
}