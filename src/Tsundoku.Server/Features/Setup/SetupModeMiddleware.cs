using Tsundoku.Server.Infrastructure.Api;
using Tsundoku.Server.Infrastructure.Health;
using Tsundoku.Shared.Api;

namespace Tsundoku.Server.Features.Setup;

/// <summary>
/// Redirects every request to the setup wizard while the application is in setup mode
/// </summary>
/// <remarks>
/// The setup page itself, the setup API, the health endpoint and the static files of the client stay reachable.
/// Other API requests are answered with 503 and the <see cref="ApiHeaders.SetupRequired"/> header, so the client can open the setup page.
/// </remarks>
public sealed class SetupModeMiddleware
{
    #region Constants

    /// <summary>
    /// Path of the setup page
    /// </summary>
    public const string SetupPagePath = "/setup";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Next middleware of the pipeline
    /// </summary>
    private readonly RequestDelegate _next;

    /// <summary>
    /// Detects the setup mode
    /// </summary>
    private readonly SetupService _setupService;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="SetupModeMiddleware"/> class
    /// </summary>
    /// <param name="next">Next middleware of the pipeline</param>
    /// <param name="setupService">Detects the setup mode</param>
    public SetupModeMiddleware(RequestDelegate next, SetupService setupService)
    {
        _next = next;
        _setupService = setupService;
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// Redirects the request in setup mode or invokes the next middleware
    /// </summary>
    /// <param name="context">Context of the request</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    public Task InvokeAsync(HttpContext context)
    {
        if (_setupService.IsSetupRequired == false || IsAllowed(context.Request))
        {
            return _next(context);
        }

        if (ApiPaths.IsApiRequest(context.Request))
        {
            context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            context.Response.Headers[ApiHeaders.SetupRequired] = "true";

            return Task.CompletedTask;
        }

        context.Response.Redirect(context.Request.PathBase + SetupPagePath);

        return Task.CompletedTask;
    }

    /// <summary>
    /// Checks whether a request stays reachable in setup mode
    /// </summary>
    /// <param name="request">Request</param>
    /// <returns><see langword="true"/> if the request is reachable in setup mode</returns>
    /// <remarks>
    /// Paths with a file extension are static files of the client, unless they target the API.
    /// </remarks>
    private static bool IsAllowed(HttpRequest request)
    {
        var path = request.Path;

        if (path.StartsWithSegments(SetupEndpoints.Path, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (ApiPaths.IsApiRequest(request))
        {
            return false;
        }

        return path.Equals(SetupPagePath, StringComparison.OrdinalIgnoreCase)
               || path.StartsWithSegments(HealthCheckExtensions.Path, StringComparison.OrdinalIgnoreCase)
               || path.StartsWithSegments("/_framework", StringComparison.OrdinalIgnoreCase)
               || Path.HasExtension(path.Value);
    }

    #endregion // Methods
}