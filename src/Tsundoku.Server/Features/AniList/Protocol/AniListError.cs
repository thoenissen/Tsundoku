namespace Tsundoku.Server.Features.AniList.Protocol;

/// <summary>
/// Reason why a query failed
/// </summary>
internal sealed class AniListError
{
    #region Properties

    /// <summary>
    /// Description of the failure
    /// </summary>
    public string? Message { get; init; }

    #endregion // Properties
}