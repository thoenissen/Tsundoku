using Tsundoku.Shared.Api;

namespace Tsundoku.Server.Infrastructure.Api;

/// <summary>
/// Rejects API requests without the anti-CSRF header
/// </summary>
/// <remarks>
/// Browsers only send custom headers cross-origin after a successful CORS preflight. The server does not allow
/// cross-origin requests, so a request carrying the header originates from the application itself.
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
            && string.Equals(context.Request.Headers[ApiHeaders.Csrf], ApiHeaders.CsrfValue, StringComparison.Ordinal) == false)
        {
            context.Response.StatusCode = StatusCodes.Status400BadRequest;

            return Task.CompletedTask;
        }

        return _next(context);
    }

    #endregion // Methods
}