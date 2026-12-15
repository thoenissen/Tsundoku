namespace Tsundoku.Server.Infrastructure.Api;

/// <summary>
/// Paths of the server API
/// </summary>
public static class ApiPaths
{
    #region Constants

    /// <summary>
    /// Prefix of every API endpoint
    /// </summary>
    public const string Prefix = "/api";

    #endregion // Constants

    #region Methods

    /// <summary>
    /// Checks whether a request targets the API
    /// </summary>
    /// <param name="request">Request</param>
    /// <returns><see langword="true"/> if the request path starts with <see cref="Prefix"/></returns>
    public static bool IsApiRequest(HttpRequest request)
    {
        return request.Path.StartsWithSegments(Prefix, StringComparison.OrdinalIgnoreCase);
    }

    #endregion // Methods
}