namespace Tsundoku.Server.Features.AniList.Protocol;

/// <summary>
/// GraphQL response
/// </summary>
/// <typeparam name="TData">Type of the result</typeparam>
internal sealed class AniListResponse<TData>
    where TData : class
{
    #region Properties

    /// <summary>
    /// Result of the query, or <see langword="null"/> if the query failed
    /// </summary>
    public TData? Data { get; init; }

    /// <summary>
    /// Reasons why the query failed
    /// </summary>
    public IReadOnlyList<AniListError?>? Errors { get; init; }

    #endregion // Properties
}