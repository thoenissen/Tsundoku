using Tsundoku.Shared.Api;

namespace Tsundoku.Server.Infrastructure.Api;

/// <summary>
/// Rejects API requests without the anti-CSRF header, except those reading a cover image and the return from AniList
/// </summary>
/// <remarks>
/// <para>
/// Browsers only send custom headers cross-origin after a successful CORS preflight. The server does not allow
/// cross-origin requests, so a request carrying the header originates from the application itself.
/// </para>
/// <para>
/// <c>GET</c> requests for cover images are exempt, because an <c>img</c> element cannot send the header. They change no data
/// of the collection; the lookup behind a cover can at most write the cache of the metadata. The <c>SameSite=Strict</c> cookie keeps
/// out other sites, and <c>Cross-Origin-Resource-Policy: same-origin</c> prevents other hosts of the same site from embedding the images.
/// </para>
/// <para>
/// The return from AniList is exempt as well, because it is a navigation started by another site. It is protected by a random
/// <c>state</c>, which has to match the encrypted <c>SameSite=Lax</c> cookie of the browser that started the link.
/// </para>
/// </remarks>
public sealed class AntiCsrfMiddleware
{
    #region Fields

    /// <summary>
    /// Next middleware of the pipeline
    /// </summary>
    private readonly RequestDelegate _next;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="AntiCsrfMiddleware"/> class
    /// </summary>
    /// <param name="next">Next middleware of the pipeline</param>
    public AntiCsrfMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// Checks the header of API requests and invokes the next middleware
    /// </summary>
    /// <param name="context">Context of the request</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    public Task InvokeAsync(HttpContext context)
    {
        if (ApiPaths.IsApiRequest(context.Request)
            && ApiPaths.IsCoverImageRequest(context.Request) == false
            && ApiPaths.IsAniListCallbackRequest(context.Request) == false
            && string.Equals(context.Request.Headers[ApiHeaders.Csrf], ApiHeaders.CsrfValue, StringComparison.Ordinal) == false)
        {
            context.Response.StatusCode = StatusCodes.Status400BadRequest;

            return Task.CompletedTask;
        }

        return _next(context);
    }

    #endregion // Methods
}