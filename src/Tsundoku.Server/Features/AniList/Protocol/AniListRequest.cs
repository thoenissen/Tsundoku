namespace Tsundoku.Server.Features.AniList.Protocol;

/// <summary>
/// GraphQL request
/// </summary>
internal sealed class AniListRequest
{
    #region Properties

    /// <summary>
    /// GraphQL document
    /// </summary>
    public required string Query { get; init; }

    /// <summary>
    /// Values of the variables of the document
    /// </summary>
    public required IReadOnlyDictionary<string, object> Variables { get; init; }

    #endregion // Properties
}