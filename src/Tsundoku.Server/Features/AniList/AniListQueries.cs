namespace Tsundoku.Server.Features.AniList;

/// <summary>
/// GraphQL documents sent to AniList
/// </summary>
/// <remarks>
/// The queries for media are limited to the formats Tsundoku supports, so media of any other kind is never returned.
/// </remarks>
internal static class AniListQueries
{
    #region Constants

    /// <summary>
    /// Finds the best matches of a search text
    /// </summary>
    public const string Search = """
                                 query ($search: String) {
                                   Page(page: 1, perPage: 20) {
                                     media(search: $search, type: MANGA, format_in: [MANGA, NOVEL, ONE_SHOT], sort: [SEARCH_MATCH]) {
                                       id
                                       title { romaji english native }
                                       format
                                       status
                                       volumes
                                       coverImage { extraLarge large }
                                     }
                                   }
                                 }
                                 """;

    /// <summary>
    /// Gets a single media
    /// </summary>
    public const string Media = """
                                query ($id: Int) {
                                  Media(id: $id, type: MANGA, format_in: [MANGA, NOVEL, ONE_SHOT]) {
                                    id
                                    title { romaji english native }
                                    format
                                    status
                                    volumes
                                    coverImage { extraLarge large }
                                  }
                                }
                                """;

    /// <summary>
    /// Gets the account the access token of the request belongs to
    /// </summary>
    public const string Viewer = """
                                 query {
                                   Viewer {
                                     id
                                     name
                                     avatar { large }
                                   }
                                 }
                                 """;

    #endregion // Constants
}