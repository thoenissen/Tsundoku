namespace Tsundoku.Server.Features.Account;

/// <summary>
/// Checks whether a browser request was sent by a page of the application itself
/// </summary>
/// <remarks>
/// <c>SameSite=Strict</c> cookies are also sent by other hosts of the same site, for example the provider on a sibling subdomain.
/// The fetch metadata and the origin sent by the browser distinguish these requests. Clients that send neither header are accepted.
/// The request is expected to reflect the public origin, which the forwarded headers of the reverse proxy ensure.
/// </remarks>
public static class SameOriginRequest
{
    #region Constants

    /// <summary>
    /// Name of the fetch metadata header describing the relation between the initiator and the target of a request
    /// </summary>
    public const string FetchSiteHeader = "Sec-Fetch-Site";

    /// <summary>
    /// Value of <see cref="FetchSiteHeader"/> for requests initiated by the same origin
    /// </summary>
    public const string SameOrigin = "same-origin";

    #endregion // Constants

    #region Methods

    /// <summary>
    /// Checks whether a request originates from the origin it is sent to
    /// </summary>
    /// <param name="request">Request</param>
    /// <returns><see langword="true"/> unless the browser reports another initiator</returns>
    public static bool IsSameOrigin(HttpRequest request)
    {
        var fetchSite = request.Headers[FetchSiteHeader].ToString();

        if (string.IsNullOrEmpty(fetchSite) == false
            && string.Equals(fetchSite, SameOrigin, StringComparison.OrdinalIgnoreCase) == false)
        {
            return false;
        }

        var origin = request.Headers.Origin.ToString();

        if (string.IsNullOrEmpty(origin))
        {
            return true;
        }

        if (Uri.TryCreate(origin, UriKind.Absolute, out var originUri) == false)
        {
            return false;
        }

        var isHttps = string.Equals(request.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase);
        var port = request.Host.Port ?? (isHttps ? 443 : 80);

        return string.Equals(originUri.Scheme, request.Scheme, StringComparison.OrdinalIgnoreCase)
               && string.Equals(originUri.Host, request.Host.Host, StringComparison.OrdinalIgnoreCase)
               && originUri.Port == port;
    }

    #endregion // Methods
}